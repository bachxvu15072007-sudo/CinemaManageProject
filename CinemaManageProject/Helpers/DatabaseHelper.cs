using System.Data;
using System.Globalization;
using System.IO;
using Dapper;
using Microsoft.Data.Sqlite;

namespace CinemaManageProject.Helpers;

/// <summary>
/// Quản lý chuỗi kết nối và mở kết nối SQLite tới cinema.db.
/// </summary>
public static class DatabaseHelper
{
    static DatabaseHelper()
    {
        // SQLite trả về Int64 cho số tròn (1.0 -> 1) và Double cho số lẻ (1.25) trên cùng một cột NUMERIC;
        // TypeHandler giúp Dapper luôn chuyển đổi an toàn sang decimal và DateOnly bất kể kiểu động từng dòng.
        SqlMapper.AddTypeHandler(new SqliteDecimalHandler());
        SqlMapper.AddTypeHandler(new SqliteDateOnlyHandler());
    }

    public static string DatabaseFilePath { get; } =
        Path.Combine(AppContext.BaseDirectory, "Database", "cinema.db");

    public static string ConnectionString { get; } =
        $"Data Source={DatabaseFilePath}";

    /// <summary>
    /// Mở kết nối SQLite và bật kiểm tra khóa ngoại cho phiên làm việc.
    /// </summary>
    public static SqliteConnection OpenConnection()
    {
        var conn = new SqliteConnection(ConnectionString);
        conn.Open();

        using SqliteCommand pragma = conn.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 5000;";
        pragma.ExecuteNonQuery();

        return conn;
    }

    /// <summary>
    /// Tự động dựng lại cinema.db từ lược đồ và dữ liệu mẫu nếu file chạy chưa tồn tại.
    /// </summary>
    public static void EnsureDatabaseExists()
    {
        if (File.Exists(DatabaseFilePath))
        {
            return;
        }

        string dbDir = Path.Combine(AppContext.BaseDirectory, "Database");
        string schemaPath = Path.Combine(dbDir, "CinemaManageDB.sql");
        string seedPath = Path.Combine(dbDir, "SeedData.sql");
        if (File.Exists(schemaPath))
        {
            RebuildDatabase(DatabaseFilePath, schemaPath, File.Exists(seedPath) ? seedPath : null);
        }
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
            using var conn = new SqliteConnection($"Data Source={targetDbPath};Pooling=False");
            conn.Open();

            using (SqliteCommand schemaCmd = conn.CreateCommand())
            {
                schemaCmd.CommandText = File.ReadAllText(schemaSqlPath);
                schemaCmd.ExecuteNonQuery();
            }

            if (!string.IsNullOrWhiteSpace(seedSqlPath))
            {
                using SqliteCommand seedCmd = conn.CreateCommand();
                seedCmd.CommandText = File.ReadAllText(seedSqlPath);
                seedCmd.ExecuteNonQuery();
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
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
