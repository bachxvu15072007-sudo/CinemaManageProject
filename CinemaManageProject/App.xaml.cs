using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.Views;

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
            CurrentUser.CustomerProfile = new Customer
            {
                CustomerId = profile.CustomerId,
                UserId = profile.UserId,
                FullName = profile.FullName,
                Phone = profile.Phone,
                Email = profile.Email,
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
        ThemeHelper.InitializeSavedTheme();
        ShowLoginWindow();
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

        _isSwitching = false;
    }

    public void Logout()
    {
        _isSwitching = true;
        CurrentUser = null;

        ShowLoginWindow();

        Views.MainWindow? oldMain = _mainWindow;
        _mainWindow = null;
        oldMain?.Close();

        _isSwitching = false;
    }

    /// <summary>
    /// Bật thanh tiêu đề tối thuần Windows 10/11 (DWM) cho Window chuẩn và tự cập nhật theo chủ đề 4 mùa / Nguyên bản.
    /// </summary>
    public static void ApplyDarkTitleBar(Window window)
    {
        window.SourceInitialized += (_, _) => RefreshWindowDarkTitleBar(window);
    }

    public static void RefreshWindowDarkTitleBar(Window window)
    {
        nint hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == nint.Zero)
        {
            return;
        }

        int useDarkMode = 1;
        _ = DwmSetWindowAttribute(hwnd, 20, ref useDarkMode, sizeof(int));

        int captionColor = ThemeHelper.Palette.DwmCaptionColorRef;
        _ = DwmSetWindowAttribute(hwnd, 35, ref captionColor, sizeof(int));

        int borderColor = ThemeHelper.Palette.DwmBorderColorRef;
        _ = DwmSetWindowAttribute(hwnd, 34, ref borderColor, sizeof(int));
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);
}
