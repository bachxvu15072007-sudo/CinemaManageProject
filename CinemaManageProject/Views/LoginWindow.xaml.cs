using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CinemaManageProject.Helpers;
using CinemaManageProject.ViewModels;
using Wpf.Ui.Controls;

namespace CinemaManageProject.Views;

/// <summary>
/// Cửa sổ đăng nhập tách rời trước khi vào MainWindow Shell, hỗ trợ 2 cột điện ảnh, chọn 5 chủ đề và hiện/ẩn mật khẩu.
/// </summary>
public partial class LoginWindow : Window
{
    private readonly LoginViewModel _viewModel;
    private bool _syncingPassword;

    public LoginWindow()
    {
        InitializeComponent();
        App.ApplyDarkTitleBar(this);

        _viewModel = new LoginViewModel();
        _viewModel.LoginSucceeded += OnLoginSucceeded;
        _viewModel.DemoPasswordRequested += SetLoginPassword;
        _viewModel.ModeSwitched += ClearPasswords;
        DataContext = _viewModel;

        Loaded += (_, _) =>
        {
            ThemeHelper.ThemeChanged += OnExternalThemeChanged;
            _viewModel.RefreshThemeState();
            UsernameTextBox.Focus();
        };
        Unloaded += (_, _) => ThemeHelper.ThemeChanged -= OnExternalThemeChanged;
    }

    private void OnExternalThemeChanged(CinemaThemeId _)
        => _viewModel.RefreshThemeState();

    private void OnSelectLoginTabClick(object sender, RoutedEventArgs e)
        => _viewModel.SetMode(false);

    private void OnSelectRegisterTabClick(object sender, RoutedEventArgs e)
        => _viewModel.SetMode(true);

    private void OnThemePillClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn &&
            Enum.TryParse(btn.CommandParameter?.ToString(), ignoreCase: true, out CinemaThemeId id))
        {
            _viewModel.SelectTheme(id);
        }
    }

    private void OnTogglePasswordVisibilityClick(object sender, RoutedEventArgs e)
    {
        _viewModel.TogglePasswordVisibility();
        PasswordEyeIcon.Symbol = _viewModel.IsPasswordVisible ? SymbolRegular.EyeOff24 : SymbolRegular.Eye24;
    }

    private void OnLoginPasswordBoxChanged(object sender, RoutedEventArgs e)
    {
        if (_syncingPassword)
        {
            return;
        }

        _syncingPassword = true;
        try
        {
            LoginPasswordTextBox.Text = LoginPasswordBox.Password;
        }
        finally
        {
            _syncingPassword = false;
        }
    }

    private void OnLoginPasswordTextChanged(object sender, TextChangedEventArgs e)
    {
        if (_syncingPassword)
        {
            return;
        }

        _syncingPassword = true;
        try
        {
            LoginPasswordBox.Password = LoginPasswordTextBox.Text;
        }
        finally
        {
            _syncingPassword = false;
        }
    }

    private void SetLoginPassword(string password)
    {
        _syncingPassword = true;
        try
        {
            LoginPasswordBox.Password = password;
            LoginPasswordTextBox.Text = password;
        }
        finally
        {
            _syncingPassword = false;
        }
    }

    private string CurrentLoginPassword =>
        _viewModel.IsPasswordVisible ? LoginPasswordTextBox.Text : LoginPasswordBox.Password;

    private void OnLoginClick(object sender, RoutedEventArgs e)
        => _viewModel.Login(CurrentLoginPassword);

    private void OnRegisterClick(object sender, RoutedEventArgs e)
        => _viewModel.Register(RegPasswordBox.Password, RegConfirmPasswordBox.Password);

    private void OnFillDemoClick(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn)
        {
            _viewModel.FillDemo(btn.Tag?.ToString());
        }
    }

    private void OnLoginPasswordKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel.Login(CurrentLoginPassword);
        }
    }

    private void OnRegisterPasswordKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel.Register(RegPasswordBox.Password, RegConfirmPasswordBox.Password);
        }
    }

    private void ClearPasswords()
    {
        SetLoginPassword(string.Empty);
        RegPasswordBox.Clear();
        RegConfirmPasswordBox.Clear();
    }

    private void OnLoginSucceeded()
        => ((App)Application.Current).CompleteLogin();
}
