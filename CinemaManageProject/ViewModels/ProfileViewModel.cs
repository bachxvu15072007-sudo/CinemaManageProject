using System.Globalization;
using CinemaManageProject.Data;
using CinemaManageProject.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CinemaManageProject.ViewModels;

/// <summary>
/// ViewModel dùng chung cho cả 3 vai trò: xem/cập nhật hồ sơ cá nhân và đổi mật khẩu an toàn.
/// </summary>
public sealed partial class ProfileViewModel : ViewModelBase
{
    private int _userId;

    [ObservableProperty] private string _username = string.Empty;
    [ObservableProperty] private string _roleDisplay = string.Empty;
    [ObservableProperty] private string _createdAtDisplay = string.Empty;
    [ObservableProperty] private string _lastLoginDisplay = string.Empty;
    [ObservableProperty] private bool _isCustomerRole;
    [ObservableProperty] private string _tierDisplay = "Member";
    [ObservableProperty] private string _loyaltyPointsText = "0 điểm";
    [ObservableProperty] private string _totalSpentText = "0đ";

    [ObservableProperty] private string _fullName = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _phone = string.Empty;
    [ObservableProperty] private string _dateOfBirthText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProfileSuccess))]
    private string? _profileSuccessMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPasswordError))]
    private string? _passwordErrorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPasswordSuccess))]
    private string? _passwordSuccessMessage;

    public bool HasProfileSuccess => !string.IsNullOrWhiteSpace(ProfileSuccessMessage);
    public bool HasPasswordError => !string.IsNullOrWhiteSpace(PasswordErrorMessage);
    public bool HasPasswordSuccess => !string.IsNullOrWhiteSpace(PasswordSuccessMessage);

    public event Action? PasswordClearRequested;
    public event Action? ProfileUpdated;

    public ProfileViewModel()
    {
        LoadData();
    }

    public override void LoadData()
    {
        ErrorMessage = null;
        ProfileSuccessMessage = null;
        User? user = App.CurrentUser;
        if (user is null)
        {
            ErrorMessage = "Chưa đăng nhập.";
            return;
        }

        _userId = user.UserId;
        UserProfileSnapshot? snapshot = UserData.LoadOwnProfile(user.UserId);
        if (snapshot is null)
        {
            ErrorMessage = "Không thể tải thông tin tài khoản từ cơ sở dữ liệu.";
            return;
        }

        Username = $"@{snapshot.Username}";
        RoleDisplay = snapshot.RoleDisplay;
        CreatedAtDisplay = snapshot.CreatedAtDisplay;
        LastLoginDisplay = snapshot.LastLoginDisplay;
        IsCustomerRole = snapshot.IsCustomerRole;
        TierDisplay = snapshot.TierDisplay;
        LoyaltyPointsText = snapshot.LoyaltyPointsText;
        TotalSpentText = snapshot.TotalSpentText;

        FullName = snapshot.FullName;
        Email = snapshot.Email;
        Phone = snapshot.Phone;
        DateOfBirthText = string.IsNullOrWhiteSpace(snapshot.DateOfBirthSql)
            ? string.Empty
            : DateTime.TryParseExact(snapshot.DateOfBirthSql, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed)
                ? parsed.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : snapshot.DateOfBirthSql;
    }

    public void SaveProfile()
    {
        ErrorMessage = null;
        ProfileSuccessMessage = null;

        string? dobSql = null;
        if (IsCustomerRole && !string.IsNullOrWhiteSpace(DateOfBirthText))
        {
            if (!DateTime.TryParseExact(
                    DateOfBirthText.Trim(),
                    ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"],
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTime parsedDob))
            {
                ErrorMessage = "Ngày sinh chưa đúng định dạng (nhập dd/MM/yyyy, ví dụ 15/08/2000).";
                return;
            }

            dobSql = parsedDob.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        UserActionResult result = UserData.UpdateOwnProfile(new OwnProfileUpdateInput(
            _userId,
            FullName,
            Email,
            Phone,
            dobSql));

        if (!result.Succeeded)
        {
            ErrorMessage = result.ErrorMessage ?? "Không thể cập nhật thông tin cá nhân.";
            return;
        }

        if (App.CurrentUser is not null)
        {
            App.CurrentUser.FullName = FullName.Trim();
            App.CurrentUser.Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim();
            App.CurrentUser.Phone = string.IsNullOrWhiteSpace(Phone) ? null : Phone.Trim();
            if (IsCustomerRole)
            {
                App.RefreshCurrentMemberProfile();
            }
        }

        LoadData();
        ProfileSuccessMessage = "Đã cập nhật thông tin cá nhân thành công.";
        ProfileUpdated?.Invoke();
    }

    public void ChangePassword(string currentPassword, string newPassword, string confirmPassword)
    {
        PasswordErrorMessage = null;
        PasswordSuccessMessage = null;

        if (!string.Equals(newPassword, confirmPassword, StringComparison.Ordinal))
        {
            PasswordErrorMessage = "Mật khẩu xác nhận không khớp với mật khẩu mới.";
            return;
        }

        UserActionResult result = UserData.ChangeOwnPassword(_userId, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            PasswordErrorMessage = result.ErrorMessage ?? "Không thể đổi mật khẩu.";
            return;
        }

        PasswordSuccessMessage = "Đã đổi mật khẩu thành công. Lần đăng nhập tiếp theo sẽ dùng mật khẩu mới.";
        PasswordClearRequested?.Invoke();
    }
}
