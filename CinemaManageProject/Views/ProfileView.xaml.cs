using System.Windows;
using System.Windows.Controls;
using CinemaManageProject.ViewModels;

namespace CinemaManageProject.Views;

/// <summary>
/// Màn hình Thông tin cá nhân và Đổi mật khẩu dùng chung cho cả 3 vai trò.
/// </summary>
public partial class ProfileView : UserControl
{
    public ProfileView()
    {
        InitializeComponent();
        DataContextChanged += OnDataContextChanged;
    }

    private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (e.OldValue is ProfileViewModel oldVm)
        {
            oldVm.PasswordClearRequested -= ClearPasswordBoxes;
        }

        if (e.NewValue is ProfileViewModel newVm)
        {
            newVm.PasswordClearRequested += ClearPasswordBoxes;
        }
    }

    private void ClearPasswordBoxes()
    {
        CurrentPasswordBox.Clear();
        NewPasswordBox.Clear();
        ConfirmPasswordBox.Clear();
    }

    private void OnSaveProfileClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel vm)
        {
            vm.SaveProfile();
        }
    }

    private void OnChangePasswordClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is ProfileViewModel vm)
        {
            vm.ChangePassword(CurrentPasswordBox.Password, NewPasswordBox.Password, ConfirmPasswordBox.Password);
        }
    }
}
