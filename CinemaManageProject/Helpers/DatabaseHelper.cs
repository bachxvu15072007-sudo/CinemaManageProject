using System.Data;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CinemaManageProject.Helpers;

/// <summary>
/// Quản lý chuỗi kết nối và mở kết nối SQLite tới cinema.db (tự phục hồi bằng SQL nhúng nếu chạy lẻ ngoài thư mục giải nén).
/// </summary>
public static class DatabaseHelper
{
    private static readonly object InitLock = new();
    private static bool _ensured;

    static DatabaseHelper()
    {
        // SQLite trả về Int64 cho số tròn (1.0 -> 1) và Double cho số lẻ (1.25) trên cùng một cột NUMERIC;
        // TypeHandler giúp Dapper luôn chuyển đổi an toàn sang decimal và DateOnly bất kể kiểu động từng dòng.
        SqlMapper.AddTypeHandler(new SqliteDecimalHandler());
        SqlMapper.AddTypeHandler(new SqliteDateOnlyHandler());
    }

    public static string FallbackDatabaseFilePath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CineverseCinema",
            "Database",
            "cinema.db");

    public static string DatabaseFilePath { get; } =
        ResolveDatabaseFilePathForDirectory(AppContext.BaseDirectory);

    public static string ConnectionString { get; } =
        new SqliteConnectionStringBuilder
        {
            DataSource = DatabaseFilePath,
            Mode = SqliteOpenMode.ReadWriteCreate
        }.ToString();

    /// <summary>
    /// Chọn đường dẫn cinema.db an toàn: ưu tiên cạnh file .exe khi đã giải nén đầy đủ và ghi được;
    /// tự chuyển sang %LocalAppData%\CineverseCinema\Database\cinema.db nếu chạy trực tiếp trong file .zip, thiếu thư mục Database hoặc thư mục chỉ đọc.
    /// </summary>
    public static string ResolveDatabaseFilePathForDirectory(string baseDirectory, string? fallbackPath = null)
    {
        string fallback = fallbackPath ?? FallbackDatabaseFilePath;
        if (string.IsNullOrWhiteSpace(baseDirectory))
        {
            return fallback;
        }

        string fullBase = Path.GetFullPath(baseDirectory);
        if (IsArchiveTempDirectory(fullBase))
        {
            return fallback;
        }

        string localDbDir = Path.Combine(fullBase, "Database");
        string localDb = Path.Combine(localDbDir, "cinema.db");
        string localSchema = Path.Combine(localDbDir, "CinemaManageDB.sql");

        bool hasLocalSource = File.Exists(localDb) || File.Exists(localSchema);
        if (!hasLocalSource)
        {
            return fallback;
        }

        string probeDir = Directory.Exists(localDbDir) ? localDbDir : fullBase;
        return IsDirectoryWritable(probeDir) ? localDb : fallback;
    }

    /// <summary>
    /// Mở kết nối SQLite và bật kiểm tra khóa ngoại cho phiên làm việc.
    /// </summary>
    public static SqliteConnection OpenConnection()
    {
        if (!_ensured || !File.Exists(DatabaseFilePath))
        {
            EnsureDatabaseExists();
        }

        var conn = new SqliteConnection(ConnectionString);
        conn.Open();

        using SqliteCommand pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();

        return conn;
    }

    /// <summary>
    /// Tự động dựng lại cinema.db từ tệp SQL trên đĩa hoặc từ tài nguyên SQL nhúng trong .exe nếu tệp chưa tồn tại hoặc không hợp lệ.
    /// </summary>
    public static void EnsureDatabaseExists()
    {
        lock (InitLock)
        {
            string? dbDirPath = Path.GetDirectoryName(Path.GetFullPath(DatabaseFilePath));
            if (!string.IsNullOrEmpty(dbDirPath))
            {
                Directory.CreateDirectory(dbDirPath);
            }

            if (IsValidCinemaDatabase(DatabaseFilePath))
            {
                _ensured = true;
                return;
            }

            string localDbDir = Path.Combine(AppContext.BaseDirectory, "Database");
            string schemaPath = Path.Combine(localDbDir, "CinemaManageDB.sql");
            string seedPath = Path.Combine(localDbDir, "SeedData.sql");

            if (File.Exists(schemaPath))
            {
                RebuildDatabase(DatabaseFilePath, schemaPath, File.Exists(seedPath) ? seedPath : null);
            }
            else
            {
                TryRebuildFromEmbeddedResources(DatabaseFilePath, schemaOnly: false);
            }

            _ensured = true;
        }
    }

    /// <summary>
    /// Đọc nội dung tệp SQL được nhúng trong assembly (CinemaManageDB.sql / SeedData.sql).
    /// </summary>
    public static bool TryReadEmbeddedSql(string fileName, out string sql)
    {
        sql = string.Empty;
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return false;
        }

        Assembly asm = typeof(DatabaseHelper).Assembly;
        string suffix = $".Database.{fileName}";
        string? resourceName = asm.GetManifestResourceNames()
            .FirstOrDefault(n => n.EndsWith(suffix, StringComparison.OrdinalIgnoreCase));

        if (resourceName is null)
        {
            return false;
        }

        using Stream? stream = asm.GetManifestResourceStream(resourceName);
        if (stream is null)
        {
            return false;
        }

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        sql = reader.ReadToEnd();
        return !string.IsNullOrWhiteSpace(sql);
    }

    /// <summary>
    /// Dựng mới tệp cinema.db từ tài nguyên SQL nhúng trong file thực thi (không cần tệp .sql bên ngoài).
    /// </summary>
    public static bool TryRebuildFromEmbeddedResources(string targetDbPath, bool schemaOnly = false)
    {
        if (!TryReadEmbeddedSql("CinemaManageDB.sql", out string schemaSql))
        {
            return false;
        }

        string? seedSql = null;
        if (!schemaOnly && TryReadEmbeddedSql("SeedData.sql", out string loadedSeed))
        {
            seedSql = loadedSeed;
        }

        RebuildDatabaseFromSql(targetDbPath, schemaSql, seedSql);
        return true;
    }

    /// <summary>
    /// Dựng mới hoàn toàn tệp SQLite từ file lược đồ (và tùy chọn file dữ liệu mẫu) bằng Microsoft.Data.Sqlite, không cần sqlite3 CLI.
    /// </summary>
    public static void RebuildDatabase(string targetDbPath, string schemaSqlPath, string? seedSqlPath = null)
    {
        if (!File.Exists(schemaSqlPath))
        {
            throw new FileNotFoundException("Không tìm thấy tệp lược đồ CinemaManageDB.sql.", schemaSqlPath);
        }

        if (!string.IsNullOrWhiteSpace(seedSqlPath) && !File.Exists(seedSqlPath))
        {
            throw new FileNotFoundException("Không tìm thấy tệp dữ liệu mẫu SeedData.sql.", seedSqlPath);
        }

        string schemaSql = File.ReadAllText(schemaSqlPath, Encoding.UTF8);
        string? seedSql = string.IsNullOrWhiteSpace(seedSqlPath) ? null : File.ReadAllText(seedSqlPath, Encoding.UTF8);
        RebuildDatabaseFromSql(targetDbPath, schemaSql, seedSql);
    }

    /// <summary>
    /// Dựng mới hoàn toàn tệp SQLite trực tiếp từ chuỗi SQL lược đồ và dữ liệu mẫu.
    /// </summary>
    public static void RebuildDatabaseFromSql(string targetDbPath, string schemaSql, string? seedSql = null)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(targetDbPath));
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        SqliteConnection.ClearAllPools();
        foreach (string path in new[] { targetDbPath, targetDbPath + "-wal", targetDbPath + "-shm", targetDbPath + "-journal" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        try
        {
            string cs = new SqliteConnectionStringBuilder
            {
                DataSource = targetDbPath,
                Pooling = false,
                Mode = SqliteOpenMode.ReadWriteCreate
            }.ToString();

            using var conn = new SqliteConnection(cs);
            conn.Open();

            using (SqliteCommand schemaCmd = conn.CreateCommand())
            {
                schemaCmd.CommandText = schemaSql;
                schemaCmd.ExecuteNonQuery();
            }

            if (!string.IsNullOrWhiteSpace(seedSql))
            {
                using SqliteCommand seedCmd = conn.CreateCommand();
                seedCmd.CommandText = seedSql;
                seedCmd.ExecuteNonQuery();
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
        }
    }

    private static bool IsArchiveTempDirectory(string fullBasePath)
    {
        string tempRoot = Path.GetFullPath(Path.GetTempPath())
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        if (!fullBasePath.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return fullBasePath.Contains(".zip", StringComparison.OrdinalIgnoreCase)
            || fullBasePath.Contains("Rar$", StringComparison.OrdinalIgnoreCase)
            || fullBasePath.Contains("7z", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDirectoryWritable(string directoryPath)
    {
        try
        {
            if (!Directory.Exists(directoryPath))
            {
                return false;
            }

            string probeFile = Path.Combine(directoryPath, $".write_probe_{Guid.NewGuid():N}.tmp");
            using (File.Create(probeFile, 1, FileOptions.DeleteOnClose))
            {
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsValidCinemaDatabase(string dbPath)
    {
        try
        {
            var info = new FileInfo(dbPath);
            if (!info.Exists || info.Length == 0)
            {
                return false;
            }

            string cs = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Pooling = false,
                Mode = SqliteOpenMode.ReadOnly
            }.ToString();

            using var conn = new SqliteConnection(cs);
            conn.Open();
            using SqliteCommand cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT 1 FROM sqlite_master WHERE type = 'table' AND name = 'Users' LIMIT 1;";
            object? result = cmd.ExecuteScalar();
            return result is not null;
        }
        catch
        {
            return false;
        }
    }

    private sealed class SqliteDecimalHandler : SqlMapper.TypeHandler<decimal>
    {
        public override decimal Parse(object value)
            => Convert.ToDecimal(value, CultureInfo.InvariantCulture);

        public override void SetValue(IDbDataParameter parameter, decimal value)
            => parameter.Value = value;
    }

    private sealed class SqliteDateOnlyHandler : SqlMapper.TypeHandler<DateOnly>
    {
        public override DateOnly Parse(object value)
        {
            if (value is DateOnly d)
            {
                return d;
            }

            if (value is DateTime dt)
            {
                return DateOnly.FromDateTime(dt);
            }

            string raw = Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
            if (DateOnly.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed))
            {
                return parsed;
            }

            return DateOnly.FromDateTime(DateTime.Parse(raw, CultureInfo.InvariantCulture));
        }

        public override void SetValue(IDbDataParameter parameter, DateOnly value)
            => parameter.Value = value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }
}
