using System.Globalization;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CinemaManageProject.Data;

public sealed record AdminUserRow
{
    public int UserId { get; init; }
    public string Username { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public bool IsActive { get; init; }
    public string CreatedAtSql { get; init; } = string.Empty;
    public string? LastLoginAtSql { get; init; }
    public int? CustomerId { get; init; }
    public string? DateOfBirthSql { get; init; }
    public int LoyaltyPoints { get; init; }
    public decimal TotalSpent { get; init; }
    public string? Tier { get; init; }
    public int StaffActivityCount { get; init; }
    public int CustomerOrdersCount { get; init; }

    public bool IsAdminRole => Role == nameof(UserRole.Admin);
    public bool IsCustomerRole => Role == nameof(UserRole.Customer);

    public string RoleDisplay => Role switch
    {
        nameof(UserRole.Admin) => "Quản trị viên",
        nameof(UserRole.Staff) => "Nhân viên",
        _ => "Khách hàng"
    };

    public string StatusDisplay => IsActive ? "Hoạt động" : "Đã khóa";

    public string CreatedAtDisplay => FormatHelper.FormatSqlDateTime(CreatedAtSql, "dd/MM/yyyy HH:mm");

    public string LastLoginDisplay => string.IsNullOrWhiteSpace(LastLoginAtSql)
        ? "Chưa đăng nhập"
        : FormatHelper.FormatSqlDateTime(LastLoginAtSql, "dd/MM/yyyy HH:mm");

    public string DateOfBirthDisplay => string.IsNullOrWhiteSpace(DateOfBirthSql)
        ? string.Empty
        : FormatHelper.FormatSqlDateTime(DateOfBirthSql, "dd/MM/yyyy");

    public string TierDisplay => string.IsNullOrWhiteSpace(Tier) ? nameof(CustomerTier.Member) : Tier;

    public string LoyaltyPointsText => FormatHelper.FormatPoints(LoyaltyPoints);

    public string TotalSpentText => FormatHelper.FormatVnd(TotalSpent);

    public string ActivitySummaryText => Role switch
    {
        nameof(UserRole.Admin) => $"Quản trị gốc • {StaffActivityCount} suất/lịch",
        nameof(UserRole.Staff) => StaffActivityCount > 0 ? $"{StaffActivityCount} đơn / soát vé" : "Chưa có giao dịch",
        _ => $"{TierDisplay} • {CustomerOrdersCount} đơn"
    };

    public bool HasBlockingHistory => Role == nameof(UserRole.Customer)
        ? CustomerOrdersCount > 0 || StaffActivityCount > 0
        : StaffActivityCount > 0;

    public bool CanHardDelete => !IsAdminRole && !HasBlockingHistory;
}

public sealed record UserSaveInput(
    int? UserId,
    string Username,
    string? NewPassword,
    string FullName,
    string? Email,
    string? Phone,
    string Role,
    bool IsActive,
    string? DateOfBirthSql);

public sealed record UserSaveResult(bool Succeeded, int UserId, string? ErrorMessage);

public sealed record UserActionResult(bool Succeeded, string? ErrorMessage);

public sealed record UserProfileSnapshot
{
    public int UserId { get; init; }
    public string Username { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public string CreatedAtSql { get; init; } = string.Empty;
    public string? LastLoginAtSql { get; init; }
    public int? CustomerId { get; init; }
    public string? DateOfBirthSql { get; init; }
    public int LoyaltyPoints { get; init; }
    public decimal TotalSpent { get; init; }
    public string? Tier { get; init; }

    public bool IsCustomerRole => Role == nameof(UserRole.Customer);
    public string RoleDisplay => Role switch
    {
        nameof(UserRole.Admin) => "Quản trị viên",
        nameof(UserRole.Staff) => "Nhân viên",
        _ => "Hội viên"
    };
    public string CreatedAtDisplay => FormatHelper.FormatSqlDateTime(CreatedAtSql, "dd/MM/yyyy HH:mm");
    public string LastLoginDisplay => string.IsNullOrWhiteSpace(LastLoginAtSql)
        ? "Chưa ghi nhận"
        : FormatHelper.FormatSqlDateTime(LastLoginAtSql, "dd/MM/yyyy HH:mm");
    public string TierDisplay => string.IsNullOrWhiteSpace(Tier) ? nameof(CustomerTier.Member) : Tier;
    public string LoyaltyPointsText => FormatHelper.FormatPoints(LoyaltyPoints);
    public string TotalSpentText => FormatHelper.FormatVnd(TotalSpent);
}

public sealed record OwnProfileUpdateInput(
    int UserId,
    string FullName,
    string? Email,
    string? Phone,
    string? DateOfBirthSql);

/// <summary>
/// Truy vấn và thao tác SQLite bằng Dapper cho quản trị Nhân sự &amp; Tài khoản (Users + đồng bộ Customers).
/// </summary>
public static class UserData
{
    private sealed class UserRoleCustomerRow
    {
        public string Role { get; init; } = string.Empty;
        public int? CustomerId { get; init; }
    }

    public static List<AdminUserRow> LoadAllUsers()
    {
        using SqliteConnection conn = DatabaseHelper.OpenConnection();
        const string sql = """
            SELECT u.UserId,
                   u.Username,
                   u.FullName,
                   COALESCE(u.Email, '') AS Email,
                   COALESCE(u.Phone, '') AS Phone,
                   u.Role,
                   u.IsActive,
                   u.CreatedAt AS CreatedAtSql,
                   u.LastLoginAt AS LastLoginAtSql,
                   c.CustomerId,
                   c.DateOfBirth AS DateOfBirthSql,
                   COALESCE(c.LoyaltyPoints, 0) AS LoyaltyPoints,
                   COALESCE(c.TotalSpent, 0) AS TotalSpent,
                   c.Tier,
                   (SELECT COUNT(*) FROM Showtimes s WHERE s.CreatedByUserId = u.UserId)
                     + (SELECT COUNT(*) FROM Orders o WHERE o.StaffUserId = u.UserId)
                     + (SELECT COUNT(*) FROM Tickets t WHERE t.CheckedInByUserId = u.UserId) AS StaffActivityCount,
                   CASE
                       WHEN c.CustomerId IS NULL THEN 0
                       ELSE (SELECT COUNT(*) FROM Orders oc WHERE oc.CustomerId = c.CustomerId)
                   END AS CustomerOrdersCount
            FROM Users u
            LEFT JOIN Customers c ON c.UserId = u.UserId
            ORDER BY CASE u.Role
                         WHEN 'Admin' THEN 0
                         WHEN 'Staff' THEN 1
                         ELSE 2
                     END,
                     u.IsActive DESC,
                     u.UserId ASC;
            """;

        return conn.Query<AdminUserRow>(sql).AsList();
    }

    internal static string? ValidateUsername(string username)
        => username.Length < 3 || username.Length > 50 || username.Any(char.IsWhiteSpace)
            ? "Tên đăng nhập phải từ 3 đến 50 ký tự và không chứa khoảng trắng."
            : null;

    internal static string? ValidateFullName(string fullName)
        => string.IsNullOrWhiteSpace(fullName) || fullName.Length > 100
            ? "Vui lòng nhập Họ và tên hợp lệ (tối đa 100 ký tự)."
            : null;

    internal static string? ValidatePhone(string phone)
        => phone.Length < 8 || phone.Length > 20 || phone.Any(char.IsWhiteSpace)
            ? "Số điện thoại phải từ 8 đến 20 ký tự và không chứa khoảng trắng."
            : null;

    internal static string? ValidateEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        if (email.Length > 100 || email.Any(char.IsWhiteSpace))
        {
            return "Email không hợp lệ (tối đa 100 ký tự và không chứa khoảng trắng).";
        }

        if (!System.Net.Mail.MailAddress.TryCreate(email, out System.Net.Mail.MailAddress? addr)
            || !string.Equals(addr.Address, email, StringComparison.OrdinalIgnoreCase)
            || !addr.Host.Contains('.', StringComparison.Ordinal)
            || addr.Host.StartsWith('.')
            || addr.Host.EndsWith('.'))
        {
            return "Định dạng email không hợp lệ (ví dụ: ten@gmail.com).";
        }

        return null;
    }

    public static UserSaveResult SaveUser(UserSaveInput input, int currentAdminUserId)
    {
        string cleanUsername = (input.Username ?? string.Empty).Trim();
        string cleanFullName = (input.FullName ?? string.Empty).Trim();
        string? cleanEmail = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
        string? cleanPhone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        string cleanRole = (input.Role ?? string.Empty).Trim();
        string? cleanDob = string.IsNullOrWhiteSpace(input.DateOfBirthSql) ? null : input.DateOfBirthSql.Trim();
        string? cleanPassword = string.IsNullOrEmpty(input.NewPassword) ? null : input.NewPassword;

        if (cleanRole != nameof(UserRole.Staff) && cleanRole != nameof(UserRole.Customer))
        {
            return new UserSaveResult(
                false,
                0,
                "Chỉ được phép tạo hoặc quản lý tài khoản Nhân viên (Staff) và Khách hàng (Customer); không thể thêm hoặc gán vai trò Quản trị viên.");
        }

        if (ValidateUsername(cleanUsername) is string userErr)
        {
            return new UserSaveResult(false, 0, userErr);
        }

        if (ValidateFullName(cleanFullName) is string nameErr)
        {
            return new UserSaveResult(false, 0, nameErr);
        }

        if (cleanRole == nameof(UserRole.Customer) && string.IsNullOrWhiteSpace(cleanPhone))
        {
            return new UserSaveResult(false, 0, "Tài khoản Khách hàng bắt buộc phải có Số điện thoại để đồng bộ hồ sơ hội viên.");
        }

        if (cleanPhone is not null && ValidatePhone(cleanPhone) is string phoneErr)
        {
            return new UserSaveResult(false, 0, phoneErr);
        }

        if (ValidateEmail(cleanEmail) is string emailErr)
        {
            return new UserSaveResult(false, 0, emailErr);
        }

        if (!input.UserId.HasValue)
        {
            if (string.IsNullOrWhiteSpace(cleanPassword) || cleanPassword.Length < 6)
            {
                return new UserSaveResult(false, 0, "Vui lòng nhập Mật khẩu từ 6 ký tự trở lên (không chỉ gồm khoảng trắng) khi tạo tài khoản mới.");
            }
        }
        else if (cleanPassword is not null && (string.IsNullOrWhiteSpace(cleanPassword) || cleanPassword.Length < 6))
        {
            return new UserSaveResult(false, 0, "Mật khẩu mới phải từ 6 ký tự trở lên và không chỉ gồm khoảng trắng (hoặc để trống để giữ mật khẩu hiện tại).");
        }

        if (cleanRole == nameof(UserRole.Customer) && cleanDob is not null)
        {
            if (!DateTime.TryParseExact(cleanDob, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDob) ||
                parsedDob.Date > DateTime.Today)
            {
                return new UserSaveResult(false, 0, "Ngày sinh không hợp lệ (chuẩn yyyy-MM-dd và không vượt quá ngày hiện tại).");
            }
        }

        try
        {
            using SqliteConnection conn = DatabaseHelper.OpenConnection();
            using SqliteTransaction tx = conn.BeginTransaction(deferred: false);

            if (input.UserId.HasValue)
            {
                string? existingRole = ReadUserRole(conn, tx, input.UserId.Value);
                if (existingRole is null)
                {
                    return new UserSaveResult(false, 0, "Không tìm thấy tài khoản cần cập nhật.");
                }

                if (existingRole == nameof(UserRole.Admin))
                {
                    return new UserSaveResult(false, 0, "Tài khoản Quản trị viên gốc được bảo vệ, không thể chỉnh sửa hoặc đổi quyền.");
                }

                if (!string.Equals(existingRole, cleanRole, StringComparison.Ordinal))
                {
                    return new UserSaveResult(false, 0, "Không thể đổi vai trò của tài khoản đã tạo.");
                }

                if (input.UserId.Value == currentAdminUserId && !input.IsActive)
                {
                    return new UserSaveResult(false, 0, "Không thể tự khóa tài khoản đang đăng nhập.");
                }
            }

            if (UsernameExists(conn, tx, cleanUsername, input.UserId))
            {
                return new UserSaveResult(false, 0, "Tên đăng nhập đã tồn tại trong hệ thống.");
            }

            if (cleanRole == nameof(UserRole.Customer) && cleanPhone is not null && CustomerPhoneExists(conn, tx, cleanPhone, input.UserId))
            {
                return new UserSaveResult(false, 0, "Số điện thoại này đã được đăng ký cho hồ sơ khách hàng khác.");
            }

            int savedUserId;
            int activeFlag = input.IsActive ? 1 : 0;
            string? hashedPassword = cleanPassword is not null
                ? PasswordHelper.HashPassword(cleanPassword)
                : null;

            if (!input.UserId.HasValue)
            {
                savedUserId = conn.ExecuteScalar<int>(
                    """
                    INSERT INTO Users (Username, Password, FullName, Email, Phone, Role, IsActive)
                    VALUES (@u, @p, @n, @e, @ph, @r, @act);
                    SELECT last_insert_rowid();
                    """,
                    new { u = cleanUsername, p = hashedPassword!, n = cleanFullName, e = cleanEmail, ph = cleanPhone, r = cleanRole, act = activeFlag },
                    tx);
            }
            else
            {
                savedUserId = input.UserId.Value;
                string updateSql = hashedPassword is not null
                    ? """
                      UPDATE Users
                      SET Username = @u, Password = @p, FullName = @n, Email = @e, Phone = @ph, IsActive = @act
                      WHERE UserId = @id;
                      """
                    : """
                      UPDATE Users
                      SET Username = @u, FullName = @n, Email = @e, Phone = @ph, IsActive = @act
                      WHERE UserId = @id;
                      """;

                conn.Execute(
                    updateSql,
                    new { id = savedUserId, u = cleanUsername, p = hashedPassword, n = cleanFullName, e = cleanEmail, ph = cleanPhone, act = activeFlag },
                    tx);
            }

            if (cleanRole == nameof(UserRole.Customer))
            {
                SyncCustomerProfile(conn, tx, savedUserId, cleanFullName, cleanPhone!, cleanEmail, cleanDob);
            }

            tx.Commit();
            return new UserSaveResult(true, savedUserId, null);
        }
        catch (SqliteException ex)
        {
            return new UserSaveResult(false, 0, $"Không thể lưu tài khoản: {ex.Message}");
        }
    }

    public static UserActionResult SetUserActive(int userId, bool isActive, int currentAdminUserId)
    {
        try
        {
            using SqliteConnection conn = DatabaseHelper.OpenConnection();
            using SqliteTransaction tx = conn.BeginTransaction(deferred: false);

            string? role = ReadUserRole(conn, tx, userId);
            if (role is null)
            {
                return new UserActionResult(false, "Không tìm thấy tài khoản.");
            }

            if (role == nameof(UserRole.Admin))
            {
                return new UserActionResult(false, "Tài khoản Quản trị viên gốc được bảo vệ, không thể khóa hoặc vô hiệu hóa.");
            }

            if (userId == currentAdminUserId && !isActive)
            {
                return new UserActionResult(false, "Không thể tự khóa tài khoản đang đăng nhập.");
            }

            conn.Execute(
                "UPDATE Users SET IsActive = @act WHERE UserId = @id;",
                new { act = isActive ? 1 : 0, id = userId },
                tx);

            tx.Commit();
            return new UserActionResult(true, null);
        }
        catch (SqliteException ex)
        {
            return new UserActionResult(false, $"Không thể cập nhật trạng thái tài khoản: {ex.Message}");
        }
    }

    public static UserActionResult DeleteUser(int userId, int currentAdminUserId)
    {
        try
        {
            using SqliteConnection conn = DatabaseHelper.OpenConnection();
            using SqliteTransaction tx = conn.BeginTransaction(deferred: false);

            UserRoleCustomerRow? info = conn.QueryFirstOrDefault<UserRoleCustomerRow>(
                """
                SELECT u.Role, c.CustomerId
                FROM Users u
                LEFT JOIN Customers c ON c.UserId = u.UserId
                WHERE u.UserId = @id
                LIMIT 1;
                """,
                new { id = userId },
                tx);

            if (info is null)
            {
                return new UserActionResult(false, "Không tìm thấy tài khoản cần xóa.");
            }

            if (info.Role == nameof(UserRole.Admin))
            {
                return new UserActionResult(false, "Tài khoản Quản trị viên gốc được bảo vệ, không thể xóa.");
            }

            if (userId == currentAdminUserId)
            {
                return new UserActionResult(false, "Không thể tự xóa tài khoản đang đăng nhập.");
            }

            int staffRefs = CountStaffReferences(conn, tx, userId);
            if (staffRefs > 0)
            {
                return new UserActionResult(
                    false,
                    $"Tài khoản nhân sự này đã phát sinh {staffRefs} suất chiếu/đơn hàng/lượt soát vé nên không thể xóa. Hãy dùng nút Khóa tài khoản.");
            }

            if (info.CustomerId.HasValue)
            {
                int custOrders = CountCustomerOrders(conn, tx, info.CustomerId.Value);
                if (custOrders > 0)
                {
                    return new UserActionResult(
                        false,
                        $"Khách hàng này đã phát sinh {custOrders} hóa đơn nên không thể xóa. Hãy dùng nút Khóa tài khoản.");
                }

                conn.Execute("DELETE FROM Customers WHERE CustomerId = @cid;", new { cid = info.CustomerId.Value }, tx);
            }

            conn.Execute("DELETE FROM Users WHERE UserId = @id;", new { id = userId }, tx);

            tx.Commit();
            return new UserActionResult(true, null);
        }
        catch (SqliteException ex)
        {
            return new UserActionResult(false, $"Không thể xóa tài khoản: {ex.Message}");
        }
    }

    public static UserProfileSnapshot? LoadOwnProfile(int userId)
    {
        using SqliteConnection conn = DatabaseHelper.OpenConnection();
        const string sql = """
            SELECT u.UserId,
                   u.Username,
                   u.FullName,
                   COALESCE(u.Email, '') AS Email,
                   COALESCE(u.Phone, '') AS Phone,
                   u.Role,
                   u.CreatedAt AS CreatedAtSql,
                   u.LastLoginAt AS LastLoginAtSql,
                   c.CustomerId,
                   c.DateOfBirth AS DateOfBirthSql,
                   COALESCE(c.LoyaltyPoints, 0) AS LoyaltyPoints,
                   COALESCE(c.TotalSpent, 0) AS TotalSpent,
                   c.Tier
            FROM Users u
            LEFT JOIN Customers c ON c.UserId = u.UserId
            WHERE u.UserId = @id
            LIMIT 1;
            """;

        return conn.QueryFirstOrDefault<UserProfileSnapshot>(sql, new { id = userId });
    }

    public static UserActionResult UpdateOwnProfile(OwnProfileUpdateInput input)
    {
        string cleanFullName = (input.FullName ?? string.Empty).Trim();
        string? cleanEmail = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
        string? cleanPhone = string.IsNullOrWhiteSpace(input.Phone) ? null : input.Phone.Trim();
        string? cleanDob = string.IsNullOrWhiteSpace(input.DateOfBirthSql) ? null : input.DateOfBirthSql.Trim();

        if (ValidateFullName(cleanFullName) is string nameErr)
        {
            return new UserActionResult(false, nameErr);
        }

        if (cleanPhone is not null && ValidatePhone(cleanPhone) is string phoneErr)
        {
            return new UserActionResult(false, phoneErr);
        }

        if (ValidateEmail(cleanEmail) is string emailErr)
        {
            return new UserActionResult(false, emailErr);
        }

        try
        {
            using SqliteConnection conn = DatabaseHelper.OpenConnection();
            using SqliteTransaction tx = conn.BeginTransaction(deferred: false);

            UserRoleCustomerRow? existing = conn.QueryFirstOrDefault<UserRoleCustomerRow>(
                """
                SELECT u.Role, c.CustomerId
                FROM Users u
                LEFT JOIN Customers c ON c.UserId = u.UserId
                WHERE u.UserId = @id
                LIMIT 1;
                """,
                new { id = input.UserId },
                tx);

            if (existing is null)
            {
                return new UserActionResult(false, "Không tìm thấy tài khoản hiện tại.");
            }

            bool isCustomer = existing.Role == nameof(UserRole.Customer);
            if (isCustomer && string.IsNullOrWhiteSpace(cleanPhone))
            {
                return new UserActionResult(false, "Tài khoản Hội viên bắt buộc phải có Số điện thoại.");
            }

            if (isCustomer && cleanDob is not null &&
                (!DateTime.TryParseExact(cleanDob, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDob) ||
                 parsedDob.Date > DateTime.Today))
            {
                return new UserActionResult(false, "Ngày sinh không hợp lệ (định dạng dd/MM/yyyy và không vượt quá ngày hiện tại).");
            }

            if (isCustomer && cleanPhone is not null && CustomerPhoneExists(conn, tx, cleanPhone, input.UserId))
            {
                return new UserActionResult(false, "Số điện thoại này đã được đăng ký cho một hội viên khác.");
            }

            conn.Execute(
                """
                UPDATE Users
                SET FullName = @n, Email = @e, Phone = @ph
                WHERE UserId = @id;
                """,
                new { id = input.UserId, n = cleanFullName, e = cleanEmail, ph = cleanPhone },
                tx);

            if (isCustomer)
            {
                SyncCustomerProfile(conn, tx, input.UserId, cleanFullName, cleanPhone!, cleanEmail, cleanDob);
            }

            tx.Commit();
            return new UserActionResult(true, null);
        }
        catch (SqliteException ex)
        {
            return new UserActionResult(false, $"Không thể cập nhật thông tin cá nhân: {ex.Message}");
        }
    }

    public static UserActionResult ChangeOwnPassword(int userId, string currentPassword, string newPassword)
    {
        if (string.IsNullOrEmpty(currentPassword))
        {
            return new UserActionResult(false, "Vui lòng nhập mật khẩu hiện tại.");
        }

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
        {
            return new UserActionResult(false, "Mật khẩu mới phải từ 6 ký tự trở lên và không chỉ gồm khoảng trắng.");
        }

        if (string.Equals(currentPassword, newPassword, StringComparison.Ordinal))
        {
            return new UserActionResult(false, "Mật khẩu mới phải khác mật khẩu hiện tại.");
        }

        try
        {
            using SqliteConnection conn = DatabaseHelper.OpenConnection();
            using SqliteTransaction tx = conn.BeginTransaction(deferred: false);

            string? storedHash = conn.QueryFirstOrDefault<string>(
                "SELECT Password FROM Users WHERE UserId = @id LIMIT 1;",
                new { id = userId },
                tx);

            if (storedHash is null)
            {
                return new UserActionResult(false, "Không tìm thấy tài khoản hiện tại.");
            }

            if (!PasswordHelper.VerifyPassword(currentPassword, storedHash, out _))
            {
                return new UserActionResult(false, "Mật khẩu hiện tại không chính xác.");
            }

            string newHash = PasswordHelper.HashPassword(newPassword);
            conn.Execute(
                "UPDATE Users SET Password = @pw WHERE UserId = @id;",
                new { pw = newHash, id = userId },
                tx);

            tx.Commit();
            return new UserActionResult(true, null);
        }
        catch (SqliteException ex)
        {
            return new UserActionResult(false, $"Không thể đổi mật khẩu: {ex.Message}");
        }
    }

    private static string? ReadUserRole(SqliteConnection conn, SqliteTransaction tx, int userId)
        => conn.QueryFirstOrDefault<string>(
            "SELECT Role FROM Users WHERE UserId = @id LIMIT 1;",
            new { id = userId },
            tx);

    private static bool UsernameExists(SqliteConnection conn, SqliteTransaction tx, string username, int? excludeUserId)
        => conn.ExecuteScalar<int?>(
            """
            SELECT 1
            FROM Users
            WHERE Username = @u COLLATE NOCASE
              AND (@id IS NULL OR UserId != @id)
            LIMIT 1;
            """,
            new { u = username, id = excludeUserId },
            tx).HasValue;

    private static bool CustomerPhoneExists(SqliteConnection conn, SqliteTransaction tx, string phone, int? excludeUserId)
        => conn.ExecuteScalar<int?>(
            """
            SELECT 1
            FROM Customers
            WHERE Phone = @ph
              AND (@uid IS NULL OR UserId IS NULL OR UserId != @uid)
            LIMIT 1;
            """,
            new { ph = phone, uid = excludeUserId },
            tx).HasValue;

    private static void SyncCustomerProfile(
        SqliteConnection conn,
        SqliteTransaction tx,
        int userId,
        string fullName,
        string phone,
        string? email,
        string? dobSql)
    {
        bool exists = conn.ExecuteScalar<int?>(
            "SELECT CustomerId FROM Customers WHERE UserId = @uid LIMIT 1;",
            new { uid = userId },
            tx).HasValue;

        string sql = exists
            ? """
              UPDATE Customers
              SET FullName = @n, Phone = @ph, Email = @e, DateOfBirth = @dob
              WHERE UserId = @uid;
              """
            : """
              INSERT INTO Customers (UserId, FullName, Phone, Email, DateOfBirth, LoyaltyPoints, TotalSpent, Tier)
              VALUES (@uid, @n, @ph, @e, @dob, 0, 0, 'Member');
              """;

        conn.Execute(sql, new { uid = userId, n = fullName, ph = phone, e = email, dob = dobSql }, tx);
    }

    private static int CountStaffReferences(SqliteConnection conn, SqliteTransaction tx, int userId)
        => conn.ExecuteScalar<int>(
            """
            SELECT
                (SELECT COUNT(*) FROM Showtimes WHERE CreatedByUserId = @id)
                + (SELECT COUNT(*) FROM Orders WHERE StaffUserId = @id)
                + (SELECT COUNT(*) FROM Tickets WHERE CheckedInByUserId = @id);
            """,
            new { id = userId },
            tx);

    private static int CountCustomerOrders(SqliteConnection conn, SqliteTransaction tx, int customerId)
        => conn.ExecuteScalar<int>(
            "SELECT COUNT(*) FROM Orders WHERE CustomerId = @cid;",
            new { cid = customerId },
            tx);
}
