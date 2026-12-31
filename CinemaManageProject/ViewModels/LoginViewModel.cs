using System.Windows.Media;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CinemaManageProject.ViewModels;

public sealed record LoginFeaturedPoster(
    string Title,
    string AgeRating,
    string DurationText,
    ImageSource? PosterImage)
{
    public bool HasPoster => PosterImage is not null;
}

/// <summary>
/// ViewModel cho LoginWindow: đăng nhập theo Users, đăng ký hội viên, chọn nhanh 5 giao diện và xem poster nổi bật.
/// </summary>
public sealed partial class LoginViewModel : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsLoginMode))]
    [NotifyPropertyChangedFor(nameof(LoginTabTag))]
    [NotifyPropertyChangedFor(nameof(RegisterTabTag))]
    private bool _isRegisterMode;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private string _regFullName = string.Empty;

    [ObservableProperty]
    private string _regPhone = string.Empty;

    [ObservableProperty]
    private string _regUsername = string.Empty;

    [ObservableProperty]
    private string _regEmail = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPasswordHidden))]
    private bool _isPasswordVisible;

    [ObservableProperty]
    private CinemaThemeOption _selectedThemeOption = ThemeHelper.GetOption(ThemeHelper.Palette.CurrentThemeId);

    [ObservableProperty]
    private string _theaterStatsText = "4 phòng chiếu · 354 ghế · Đặt vé trực tuyến";

    [ObservableProperty]
    private LoginFeaturedPoster? _heroCenterPoster;

    [ObservableProperty]
    private LoginFeaturedPoster? _heroLeftPoster;

    [ObservableProperty]
    private LoginFeaturedPoster? _heroRightPoster;

    [ObservableProperty]
    private bool _hasFeaturedPosters;

    public IReadOnlyList<CinemaThemeOption> ThemeOptions => ThemeHelper.ThemeOptions;

    public bool IsLoginMode => !IsRegisterMode;
    public bool IsPasswordHidden => !IsPasswordVisible;
    public string LoginTabTag => IsRegisterMode ? "Inactive" : "Active";
    public string RegisterTabTag => IsRegisterMode ? "Active" : "Inactive";

    public string SpringTag => ThemeHelper.Palette.CurrentThemeId == CinemaThemeId.Spring ? "Active" : "Inactive";
    public string SummerTag => ThemeHelper.Palette.CurrentThemeId == CinemaThemeId.Summer ? "Active" : "Inactive";
    public string AutumnTag => ThemeHelper.Palette.CurrentThemeId == CinemaThemeId.Autumn ? "Active" : "Inactive";
    public string WinterTag => ThemeHelper.Palette.CurrentThemeId == CinemaThemeId.Winter ? "Active" : "Inactive";
    public string OriginalTag => ThemeHelper.Palette.CurrentThemeId == CinemaThemeId.Original ? "Active" : "Inactive";

    public event Action? LoginSucceeded;
    public event Action<string>? DemoPasswordRequested;
    public event Action? ModeSwitched;

    public LoginViewModel()
    {
        LoadHeroShowcase();
    }

    partial void OnSelectedThemeOptionChanged(CinemaThemeOption value)
    {
        if (value is not null && ThemeHelper.Palette.CurrentThemeId != value.Id)
        {
            ThemeHelper.ApplyTheme(value.Id);
        }

        NotifyThemeTagsChanged();
    }

    public void SelectTheme(CinemaThemeId themeId)
    {
        SelectedThemeOption = ThemeHelper.GetOption(themeId);
        if (ThemeHelper.Palette.CurrentThemeId != themeId)
        {
            ThemeHelper.ApplyTheme(themeId);
        }

        NotifyThemeTagsChanged();
    }

    public void RefreshThemeState()
    {
        SelectedThemeOption = ThemeHelper.GetOption(ThemeHelper.Palette.CurrentThemeId);
        NotifyThemeTagsChanged();
    }

    public void SetMode(bool registerMode)
    {
        if (IsRegisterMode == registerMode)
        {
            return;
        }

        ErrorMessage = null;
        IsRegisterMode = registerMode;
        ModeSwitched?.Invoke();
    }

    public void ToggleMode()
        => SetMode(!IsRegisterMode);

    public void TogglePasswordVisibility()
        => IsPasswordVisible = !IsPasswordVisible;

    public void Login(string password)
    {
        ErrorMessage = null;
        string cleanUser = (Username ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(cleanUser) || string.IsNullOrEmpty(password))
        {
            ErrorMessage = "Vui lòng nhập đầy đủ tên đăng nhập và mật khẩu.";
            return;
        }

        AuthResult result = AuthData.Authenticate(cleanUser, password);
        if (!result.Succeeded || result.User is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Tên đăng nhập hoặc mật khẩu không đúng.";
            return;
        }

        App.CurrentUser = result.User;
        LoginSucceeded?.Invoke();
    }

    public void Register(string password, string confirmPassword)
    {
        ErrorMessage = null;
        string cleanName = (RegFullName ?? string.Empty).Trim();
        string cleanPhone = (RegPhone ?? string.Empty).Trim();
        string cleanUser = (RegUsername ?? string.Empty).Trim();
        string? cleanEmail = string.IsNullOrWhiteSpace(RegEmail) ? null : RegEmail.Trim();

        if (string.IsNullOrWhiteSpace(cleanName) || string.IsNullOrWhiteSpace(cleanPhone) ||
            string.IsNullOrWhiteSpace(cleanUser) || string.IsNullOrEmpty(password))
        {
            ErrorMessage = "Vui lòng điền đầy đủ Họ tên, Số điện thoại, Tên đăng nhập và Mật khẩu.";
            return;
        }

        if (password.Length < 6)
        {
            ErrorMessage = "Mật khẩu phải từ 6 ký tự trở lên.";
            return;
        }

        if (!string.Equals(password, confirmPassword, StringComparison.Ordinal))
        {
            ErrorMessage = "Mật khẩu xác nhận không khớp.";
            return;
        }

        AuthResult result = AuthData.RegisterCustomer(cleanName, cleanPhone, cleanUser, cleanEmail, password);
        if (!result.Succeeded || result.User is null)
        {
            ErrorMessage = result.ErrorMessage ?? "Không thể đăng ký tài khoản.";
            return;
        }

        App.CurrentUser = result.User;
        LoginSucceeded?.Invoke();
    }

    public void FillDemo(string? role)
    {
        if (IsRegisterMode)
        {
            IsRegisterMode = false;
            ModeSwitched?.Invoke();
        }

        ErrorMessage = null;
        (string user, string pass) = role switch
        {
            "Admin" => ("admin", "Admin@123"),
            "Staff" => ("staff1", "Staff@123"),
            _ => ("khach1", "Khach@123")
        };

        Username = user;
        DemoPasswordRequested?.Invoke(pass);
    }

    private void NotifyThemeTagsChanged()
    {
        OnPropertyChanged(nameof(SpringTag));
        OnPropertyChanged(nameof(SummerTag));
        OnPropertyChanged(nameof(AutumnTag));
        OnPropertyChanged(nameof(WinterTag));
        OnPropertyChanged(nameof(OriginalTag));
    }

    private void LoadHeroShowcase()
    {
        try
        {
            List<AdminRoomRow> rooms = RoomData.LoadAllRooms();
            List<AdminMovieRow> movies = MovieData.LoadAllMovies();

            int activeRooms = rooms.Count(r => r.IsActive);
            int totalSeats = rooms.Sum(r => r.TotalSeats);
            int nowShowingCount = movies.Count(m => string.Equals(m.Status, "NowShowing", StringComparison.OrdinalIgnoreCase));

            if (activeRooms > 0 || nowShowingCount > 0)
            {
                TheaterStatsText = $"{activeRooms} phòng chiếu · {totalSeats} ghế · {nowShowingCount} phim đang chiếu";
            }

            List<LoginFeaturedPoster> featured = movies
                .Where(m => string.Equals(m.Status, "NowShowing", StringComparison.OrdinalIgnoreCase))
                .Concat(movies.Where(m => !string.Equals(m.Status, "NowShowing", StringComparison.OrdinalIgnoreCase)))
                .Select(m => new LoginFeaturedPoster(
                    m.Title,
                    m.AgeRatingText,
                    m.DurationText,
                    PosterHelper.TryLoadPoster(m.PosterPath)))
                .Where(p => p.HasPoster)
                .Take(3)
                .ToList();

            if (featured.Count >= 1)
            {
                HeroCenterPoster = featured[0];
                HasFeaturedPosters = true;
            }

            if (featured.Count >= 2)
            {
                HeroLeftPoster = featured[1];
            }

            if (featured.Count >= 3)
            {
                HeroRightPoster = featured[2];
            }
        }
        catch
        {
            // Bỏ qua lỗi nạp poster/thống kê khi CSDL chưa sẵn sàng hoặc chạy unit test.
            HasFeaturedPosters = false;
        }
    }
}
