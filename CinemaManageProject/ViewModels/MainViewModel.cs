using System.Collections.ObjectModel;
using System.Windows;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.ViewModels.Admin;
using CinemaManageProject.ViewModels.Customer;
using CinemaManageProject.ViewModels.Staff;
using CommunityToolkit.Mvvm.ComponentModel;
using Wpf.Ui.Controls;

namespace CinemaManageProject.ViewModels;

public sealed partial class SidebarMenuItem : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActiveTag))]
    private bool _isSelected;

    public SidebarMenuItem(string key, string label, SymbolRegular iconSymbol = SymbolRegular.Board24)
    {
        Key = key;
        Label = label;
        IconSymbol = iconSymbol;
    }

    public string Key { get; }
    public string Label { get; }
    public SymbolRegular IconSymbol { get; }
    public string? ActiveTag => IsSelected ? "Active" : null;
}

/// <summary>
/// ViewModel Shell của MainWindow: quản lý Sidebar theo vai trò và nạp màn hình tương ứng.
/// </summary>
public sealed partial class MainViewModel : ViewModelBase
{
    [ObservableProperty]
    private ViewModelBase? _currentDashboard;

    [ObservableProperty]
    private string _pageTitle = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SidebarToggleSymbol))]
    [NotifyPropertyChangedFor(nameof(SidebarToggleToolTip))]
    private bool _isSidebarOpen = true;

    [ObservableProperty]
    private CinemaThemeOption _selectedThemeOption;

    [ObservableProperty]
    private string _userFullName = string.Empty;

    public MainViewModel()
    {
        User user = App.CurrentUser
            ?? throw new InvalidOperationException("Chưa đăng nhập.");

        _userFullName = user.FullName;
        UsernameDisplay = $"@{user.Username}";
        RoleDisplay = user.Role switch
        {
            UserRole.Admin => "Quản trị",
            UserRole.Staff => "Nhân viên",
            _ => "Hội viên"
        };

        _selectedThemeOption = ThemeHelper.GetOption(ThemeHelper.Palette.CurrentThemeId);

        BuildSidebar(user.Role);
        LoadRoleDashboard(user.Role);
    }

    public void RefreshCurrentUserHeader()
    {
        if (App.CurrentUser is not null)
        {
            UserFullName = App.CurrentUser.FullName;
        }
    }

    public IReadOnlyList<CinemaThemeOption> ThemeOptions => ThemeHelper.ThemeOptions;

    partial void OnSelectedThemeOptionChanged(CinemaThemeOption value)
    {
        if (value is not null && ThemeHelper.Palette.CurrentThemeId != value.Id)
        {
            ThemeHelper.ApplyTheme(value.Id);
        }
    }

    public string UsernameDisplay { get; }
    public string RoleDisplay { get; }

    public SymbolRegular SidebarToggleSymbol => IsSidebarOpen
        ? SymbolRegular.PanelLeftContract24
        : SymbolRegular.PanelLeftExpand24;
    public string SidebarToggleToolTip => IsSidebarOpen ? "Thu gọn thanh bên" : "Mở thanh bên";

    public ObservableCollection<SidebarMenuItem> MenuItems { get; } = [];

    public void ToggleSidebar() => IsSidebarOpen = !IsSidebarOpen;
    public void RefreshCurrentDashboard() => CurrentDashboard?.LoadData();
    public void Logout() => ((App)Application.Current).Logout();

    public void SelectMenu(SidebarMenuItem? item)
    {
        if (item is null)
        {
            return;
        }

        foreach (SidebarMenuItem m in MenuItems)
        {
            m.IsSelected = ReferenceEquals(m, item);
        }

        PageTitle = item.Label;
        switch (item.Key)
        {
            case "dashboard":
                if (CurrentDashboard is AdminDashboardViewModel or StaffDashboardViewModel or CustomerDashboardViewModel)
                {
                    CurrentDashboard.LoadData();
                }
                else
                {
                    LoadRoleDashboard(App.CurrentUser?.Role ?? UserRole.Customer);
                }
                break;

            case "movies": SwitchOrReload(() => new AdminMoviesViewModel()); break;
            case "rooms": SwitchOrReload(() => new AdminRoomsViewModel()); break;
            case "showtimes": SwitchOrReload(() => new AdminShowtimesViewModel()); break;
            case "orders": SwitchOrReload(() => new AdminOrdersViewModel()); break;
            case "users": SwitchOrReload(() => new AdminUsersViewModel()); break;
            case "pos": SwitchOrReload(() => new StaffPosViewModel()); break;
            case "checkin": SwitchOrReload(() => new StaffCheckInViewModel()); break;
            case "customers": SwitchOrReload(() => new StaffCustomersViewModel()); break;
            case "browse": SwitchOrReload(() => new CustomerBrowseViewModel()); break;
            case "mytickets": SwitchOrReload(() => new CustomerMyTicketsViewModel()); break;
            case "profile":
                if (CurrentDashboard is ProfileViewModel)
                {
                    CurrentDashboard.LoadData();
                }
                else
                {
                    var profileVm = new ProfileViewModel();
                    profileVm.ProfileUpdated += RefreshCurrentUserHeader;
                    CurrentDashboard = profileVm;
                }
                break;
            default: CurrentDashboard?.LoadData(); break;
        }
    }

    private void SwitchOrReload<T>(Func<T> factory) where T : ViewModelBase
    {
        if (CurrentDashboard is T)
        {
            CurrentDashboard.LoadData();
        }
        else
        {
            CurrentDashboard = factory();
        }
    }

    private void BuildSidebar(UserRole role)
    {
        MenuItems.Clear();

        switch (role)
        {
            case UserRole.Admin:
                PageTitle = "Tổng quan";
                MenuItems.Add(new SidebarMenuItem("dashboard", "Tổng quan", SymbolRegular.Board24) { IsSelected = true });
                MenuItems.Add(new SidebarMenuItem("movies", "Phim & thể loại", SymbolRegular.MoviesAndTv24));
                MenuItems.Add(new SidebarMenuItem("rooms", "Phòng & sơ đồ ghế", SymbolRegular.Desktop24));
                MenuItems.Add(new SidebarMenuItem("showtimes", "Lịch chiếu", SymbolRegular.Clock24));
                MenuItems.Add(new SidebarMenuItem("orders", "Hóa đơn & doanh thu", SymbolRegular.Receipt24));
                MenuItems.Add(new SidebarMenuItem("users", "Nhân sự & tài khoản", SymbolRegular.People24));
                MenuItems.Add(new SidebarMenuItem("profile", "Thông tin cá nhân", SymbolRegular.Person24));
                break;

            case UserRole.Staff:
                PageTitle = "Tổng quan quầy vé";
                MenuItems.Add(new SidebarMenuItem("dashboard", "Tổng quan quầy vé", SymbolRegular.Board24) { IsSelected = true });
                MenuItems.Add(new SidebarMenuItem("pos", "Bán vé tại quầy", SymbolRegular.TicketDiagonal24));
                MenuItems.Add(new SidebarMenuItem("checkin", "Soát vé check-in", SymbolRegular.CheckmarkCircle24));
                MenuItems.Add(new SidebarMenuItem("customers", "Khách hàng", SymbolRegular.People24));
                MenuItems.Add(new SidebarMenuItem("profile", "Thông tin cá nhân", SymbolRegular.Person24));
                break;

            default:
                PageTitle = "Trang chủ";
                MenuItems.Add(new SidebarMenuItem("dashboard", "Trang chủ", SymbolRegular.Board24) { IsSelected = true });
                MenuItems.Add(new SidebarMenuItem("browse", "Phim & lịch chiếu", SymbolRegular.Filmstrip24));
                MenuItems.Add(new SidebarMenuItem("mytickets", "Vé của tôi", SymbolRegular.TicketDiagonal24));
                MenuItems.Add(new SidebarMenuItem("profile", "Thông tin cá nhân", SymbolRegular.Person24));
                break;
        }
    }

    private void LoadRoleDashboard(UserRole role)
    {
        CurrentDashboard = role switch
        {
            UserRole.Admin => new AdminDashboardViewModel(),
            UserRole.Staff => new StaffDashboardViewModel(),
            _ => new CustomerDashboardViewModel()
        };
    }
}
