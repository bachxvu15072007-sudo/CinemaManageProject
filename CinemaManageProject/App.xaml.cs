using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.Views;
using Wpf.Ui.Appearance;

namespace CinemaManageProject;

/// <summary>
/// Điểm khởi chạy ứng dụng WPF, lưu phiên người dùng và điều phối luồng LoginWindow &lt;-&gt; MainWindow.
/// </summary>
public partial class App : Application
{
    private LoginWindow? _loginWindow;
    private Views.MainWindow? _mainWindow;
    private bool _isSwitching;

    public static User? CurrentUser { get; set; }

    /// <summary>
    /// Nạp lại hồ sơ hội viên của người dùng đang đăng nhập từ DB và đồng bộ vào <see cref="CurrentUser"/>.
    /// </summary>
    public static BookingCustomerSummary? RefreshCurrentMemberProfile()
    {
        if (CurrentUser is null)
        {
            return null;
        }

        BookingCustomerSummary? profile = CurrentUser.CustomerProfile is not null
            ? BookingData.FindCustomerById(CurrentUser.CustomerProfile.CustomerId)
            : BookingData.FindCustomerByUserId(CurrentUser.UserId);

        if (profile is not null)
        {
            DateOnly? dob = !string.IsNullOrWhiteSpace(profile.DateOfBirthSql)
                && DateOnly.TryParseExact(profile.DateOfBirthSql, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out DateOnly parsedDob)
                ? parsedDob
                : null;

            CurrentUser.CustomerProfile = new Customer
            {
                CustomerId = profile.CustomerId,
                UserId = profile.UserId,
                FullName = profile.FullName,
                Phone = profile.Phone,
                Email = profile.Email,
                DateOfBirth = dob,
                LoyaltyPoints = profile.LoyaltyPoints,
                TotalSpent = profile.TotalSpent,
                Tier = Enum.TryParse(profile.Tier, true, out CustomerTier tier) ? tier : CustomerTier.Member
            };
        }

        return profile;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (TryHandleCliCommands(e.Args, out int exitCode))
        {
            Shutdown(exitCode);
            return;
        }

        DatabaseHelper.EnsureDatabaseExists();
        ApplicationAccentColorManager.Apply(Color.FromRgb(0xE5, 0xA9, 0x3C), ApplicationTheme.Dark);
        ShowLoginWindow();
    }

    private static bool TryHandleCliCommands(string[] args, out int exitCode)
    {
        exitCode = 0;
        if (!args.Any(a => string.Equals(a, "--rebuild-db", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        try
        {
            bool schemaOnly = args.Any(a => string.Equals(a, "--schema-only", StringComparison.OrdinalIgnoreCase));
            string dbDir = Path.Combine(AppContext.BaseDirectory, "Database");

            string targetDb = ReadArgValue(args, "--db-path") ?? DatabaseHelper.DatabaseFilePath;
            string schemaPath = ReadArgValue(args, "--schema") ?? Path.Combine(dbDir, "CinemaManageDB.sql");
            string? seedPath = schemaOnly ? null : ReadArgValue(args, "--seed") ?? Path.Combine(dbDir, "SeedData.sql");

            DatabaseHelper.RebuildDatabase(targetDb, schemaPath, seedPath);
            return true;
        }
        catch
        {
            exitCode = 1;
            return true;
        }
    }

    private static string? ReadArgValue(string[] args, string prefix)
    {
        string key = prefix + "=";
        foreach (string arg in args)
        {
            if (arg.StartsWith(key, StringComparison.OrdinalIgnoreCase))
            {
                string value = arg[key.Length..].Trim().Trim('"');
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
        }

        return null;
    }

    public void ShowLoginWindow()
    {
        var login = new LoginWindow();
        login.Closed += (_, _) =>
        {
            if (!_isSwitching)
            {
                Shutdown();
            }
        };

        _loginWindow = login;
        MainWindow = login;
        login.Show();
    }

    public void CompleteLogin()
    {
        _isSwitching = true;
        try
        {
            var main = new Views.MainWindow();
            main.Closed += (_, _) =>
            {
                if (!_isSwitching)
                {
                    Shutdown();
                }
            };

            _mainWindow = main;
            MainWindow = main;
            main.Show();

            LoginWindow? oldLogin = _loginWindow;
            _loginWindow = null;
            oldLogin?.Close();
        }
        finally
        {
            _isSwitching = false;
        }
    }

    public void Logout()
    {
        _isSwitching = true;
        try
        {
            CurrentUser = null;

            ShowLoginWindow();

            Views.MainWindow? oldMain = _mainWindow;
            _mainWindow = null;
            oldMain?.Close();
        }
        finally
        {
            _isSwitching = false;
        }
    }

    /// <summary>
    /// Bật thanh tiêu đề tối thuần Windows 10/11 (DWM) cho Window chuẩn mà không dùng WindowChrome/FluentWindow.
    /// </summary>
    public static void ApplyDarkTitleBar(Window window)
    {
        window.SourceInitialized += (_, _) =>
        {
            nint hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == nint.Zero)
            {
                return;
            }

            int useDarkMode = 1;
            _ = DwmSetWindowAttribute(hwnd, 20, ref useDarkMode, sizeof(int));

            // COLORREF (0x00BBGGRR) cho màu nền #12110F và viền #2B2926 (Warm Charcoal) trên Windows 11
            int captionColor = 0x000F1112;
            _ = DwmSetWindowAttribute(hwnd, 35, ref captionColor, sizeof(int));

            int borderColor = 0x0026292B;
            _ = DwmSetWindowAttribute(hwnd, 34, ref borderColor, sizeof(int));
        };
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);
}
