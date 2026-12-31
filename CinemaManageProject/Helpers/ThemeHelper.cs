using System.IO;
using System.Windows;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace CinemaManageProject.Helpers;

/// <summary>
/// 5 chủ đề giao diện của CINEVERSE CINEMA: 4 mùa (Xuân, Hạ, Thu, Đông) và giao diện Nguyên bản (#5 mặc định).
/// </summary>
public enum CinemaThemeId
{
    Spring = 0,
    Summer = 1,
    Autumn = 2,
    Winter = 3,
    Original = 4
}

public sealed record CinemaThemeOption(
    CinemaThemeId Id,
    string ShortName,
    string DisplayName,
    string Description,
    SymbolRegular IconSymbol,
    string AccentHex)
{
    public override string ToString() => DisplayName;
}

/// <summary>
/// Tập hợp Brush đã đóng băng (frozen) phát sự kiện INotifyPropertyChanged để toàn bộ WPF Style cập nhật màu tức thì.
/// </summary>
public sealed partial class ThemePaletteState : ObservableObject
{
    [ObservableProperty] private CinemaThemeId _currentThemeId = CinemaThemeId.Original;
    [ObservableProperty] private string _currentThemeDisplayName = "Nguyên bản · Rạp Cổ Điển";
    [ObservableProperty] private SymbolRegular _currentThemeIcon = SymbolRegular.MoviesAndTv24;

    [ObservableProperty] private Brush _bgDeepBrush = ThemeHelper.FreezeSolid("#12110F");
    [ObservableProperty] private Brush _bgBaseBrush = ThemeHelper.FreezeSolid("#161513");
    [ObservableProperty] private Brush _bgCardBrush = ThemeHelper.FreezeSolid("#1C1A18");
    [ObservableProperty] private Brush _bgElevatedBrush = ThemeHelper.FreezeSolid("#262421");
    [ObservableProperty] private Brush _bgHoverBrush = ThemeHelper.FreezeSolid("#2F2C28");
    [ObservableProperty] private Brush _bgAltRowBrush = ThemeHelper.FreezeSolid("#201E1B");
    [ObservableProperty] private Brush _bgSelectedRowBrush = ThemeHelper.FreezeSolid("#2C2820");

    [ObservableProperty] private Brush _accentBrush = ThemeHelper.FreezeSolid("#E5A93C");
    [ObservableProperty] private Brush _accentHoverBrush = ThemeHelper.FreezeSolid("#F0B954");
    [ObservableProperty] private Brush _accentSoftBrush = ThemeHelper.FreezeSolid("#1AE5A93C");
    [ObservableProperty] private Brush _accentBorderBrush = ThemeHelper.FreezeSolid("#4DE5A93C");
    [ObservableProperty] private Brush _accentStrongBorderBrush = ThemeHelper.FreezeSolid("#B3E5A93C");
    [ObservableProperty] private Brush _accentSelectionBrush = ThemeHelper.FreezeSolid("#55E5A93C");

    [ObservableProperty] private Brush _textPrimaryBrush = ThemeHelper.FreezeSolid("#EFE9DE");
    [ObservableProperty] private Brush _textSecondaryBrush = ThemeHelper.FreezeSolid("#AAA398");
    [ObservableProperty] private Brush _textMutedBrush = ThemeHelper.FreezeSolid("#948D82");

    [ObservableProperty] private Brush _borderHairlineBrush = ThemeHelper.FreezeSolid("#18EFE9DE");
    [ObservableProperty] private Brush _borderStrongBrush = ThemeHelper.FreezeSolid("#24EFE9DE");
    [ObservableProperty] private Brush _ambientWashBrush = Brushes.Transparent;

    public Color AccentColor { get; internal set; } = Color.FromRgb(0xE5, 0xA9, 0x3C);
    public string AccentHex { get; internal set; } = "#E5A93C";
    public int DwmCaptionColorRef { get; internal set; } = 0x000F1112;
    public int DwmBorderColorRef { get; internal set; } = 0x0026292B;
}

/// <summary>
/// Quản lý chuyển đổi giao diện 4 mùa (Xuân, Hạ, Thu, Đông) + Nguyên bản (#5), lưu tùy chọn cục bộ và đồng bộ thanh tiêu đề DWM.
/// </summary>
public static class ThemeHelper
{
    private sealed record ThemeSpec(
        CinemaThemeId Id,
        string ShortName,
        string DisplayName,
        string Description,
        SymbolRegular IconSymbol,
        string BgDeep,
        string BgBase,
        string BgCard,
        string BgElevated,
        string BgHover,
        string BgAltRow,
        string BgSelectedRow,
        string Accent,
        string AccentHover,
        string AccentSoft,
        string AccentBorder,
        string AccentStrongBorder,
        string AccentSelection,
        string TextPrimary,
        string TextSecondary,
        string TextMuted,
        string BorderHairline,
        string BorderStrong,
        string? AmbientStartHex,
        string? AmbientMidHex,
        int DwmCaptionColorRef,
        int DwmBorderColorRef);

    private static readonly IReadOnlyList<ThemeSpec> Specs =
    [
        new(
            CinemaThemeId.Spring,
            "Xuân",
            "Xuân · Hoa Anh Đào",
            "Tông tối ấm pha sắc hồng anh đào dịu nhẹ",
            SymbolRegular.LeafTwo24,
            BgDeep: "#151014",
            BgBase: "#1A1418",
            BgCard: "#221A20",
            BgElevated: "#2C2229",
            BgHover: "#362A32",
            BgAltRow: "#261E24",
            BgSelectedRow: "#382430",
            Accent: "#F28FB1",
            AccentHover: "#F7A8C3",
            AccentSoft: "#1FF28FB1",
            AccentBorder: "#66F28FB1",
            AccentStrongBorder: "#BFF28FB1",
            AccentSelection: "#55F28FB1",
            TextPrimary: "#F7EDF1",
            TextSecondary: "#BEB0B6",
            TextMuted: "#9E8F96",
            BorderHairline: "#1CF7EDF1",
            BorderStrong: "#2CF7EDF1",
            AmbientStartHex: "#24F28FB1",
            AmbientMidHex: "#0CE8B4D0",
            DwmCaptionColorRef: 0x00141015,
            DwmBorderColorRef: 0x0029222C),

        new(
            CinemaThemeId.Summer,
            "Hạ",
            "Hạ · Biển Xanh",
            "Nền xanh đại dương sâu và điểm nhấn lam rực rỡ",
            SymbolRegular.WeatherSunny24,
            BgDeep: "#0D151B",
            BgBase: "#111C24",
            BgCard: "#17242E",
            BgElevated: "#1F303D",
            BgHover: "#273C4B",
            BgAltRow: "#1B2934",
            BgSelectedRow: "#1D374A",
            Accent: "#38BDF8",
            AccentHover: "#60CCF9",
            AccentSoft: "#1F38BDF8",
            AccentBorder: "#6638BDF8",
            AccentStrongBorder: "#BF38BDF8",
            AccentSelection: "#5538BDF8",
            TextPrimary: "#EAF4FA",
            TextSecondary: "#A8BDCB",
            TextMuted: "#839CAE",
            BorderHairline: "#1CEAF4FA",
            BorderStrong: "#2CEAF4FA",
            AmbientStartHex: "#2438BDF8",
            AmbientMidHex: "#0CF5C451",
            DwmCaptionColorRef: 0x001B150D,
            DwmBorderColorRef: 0x003D301F),

        new(
            CinemaThemeId.Autumn,
            "Thu",
            "Thu · Lá Phong",
            "Sắc nâu gỗ trầm ấm kết hợp cam lá phong cổ điển",
            SymbolRegular.Sparkle24,
            BgDeep: "#17100C",
            BgBase: "#1D1510",
            BgCard: "#261B15",
            BgElevated: "#32241C",
            BgHover: "#3E2D23",
            BgAltRow: "#2B1F18",
            BgSelectedRow: "#40291B",
            Accent: "#EE8243",
            AccentHover: "#F59B64",
            AccentSoft: "#1FEE8243",
            AccentBorder: "#66EE8243",
            AccentStrongBorder: "#BFEE8243",
            AccentSelection: "#55EE8243",
            TextPrimary: "#F5EBE1",
            TextSecondary: "#BEA896",
            TextMuted: "#9E8978",
            BorderHairline: "#1CF5EBE1",
            BorderStrong: "#2CF5EBE1",
            AmbientStartHex: "#24EE8243",
            AmbientMidHex: "#0CD95D39",
            DwmCaptionColorRef: 0x000C1017,
            DwmBorderColorRef: 0x001C2432),

        new(
            CinemaThemeId.Winter,
            "Đông",
            "Đông · Tuyết Băng",
            "Nền đêm xanh băng lạnh cùng ánh cực quang tinh khiết",
            SymbolRegular.WeatherSnowflake24,
            BgDeep: "#0E131B",
            BgBase: "#131924",
            BgCard: "#192130",
            BgElevated: "#222C3F",
            BgHover: "#2B374E",
            BgAltRow: "#1D2637",
            BgSelectedRow: "#23344F",
            Accent: "#8CC8FF",
            AccentHover: "#AAD7FF",
            AccentSoft: "#1F8CC8FF",
            AccentBorder: "#668CC8FF",
            AccentStrongBorder: "#BF8CC8FF",
            AccentSelection: "#558CC8FF",
            TextPrimary: "#EDF3FA",
            TextSecondary: "#AEBBD0",
            TextMuted: "#8A99B0",
            BorderHairline: "#1CEDF3FA",
            BorderStrong: "#2CEDF3FA",
            AmbientStartHex: "#248CC8FF",
            AmbientMidHex: "#0CA5B4FC",
            DwmCaptionColorRef: 0x001B130E,
            DwmBorderColorRef: 0x003F2C22),

        new(
            CinemaThemeId.Original,
            "Nguyên bản",
            "Nguyên bản · Rạp Cổ Điển",
            "Giao diện gốc Warm Charcoal & Marquee Amber",
            SymbolRegular.MoviesAndTv24,
            BgDeep: "#12110F",
            BgBase: "#161513",
            BgCard: "#1C1A18",
            BgElevated: "#262421",
            BgHover: "#2F2C28",
            BgAltRow: "#201E1B",
            BgSelectedRow: "#2C2820",
            Accent: "#E5A93C",
            AccentHover: "#F0B954",
            AccentSoft: "#1AE5A93C",
            AccentBorder: "#4DE5A93C",
            AccentStrongBorder: "#B3E5A93C",
            AccentSelection: "#55E5A93C",
            TextPrimary: "#EFE9DE",
            TextSecondary: "#AAA398",
            TextMuted: "#948D82",
            BorderHairline: "#18EFE9DE",
            BorderStrong: "#24EFE9DE",
            AmbientStartHex: null,
            AmbientMidHex: null,
            DwmCaptionColorRef: 0x000F1112,
            DwmBorderColorRef: 0x0026292B)
    ];

    private static string PreferenceFilePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CineverseCinema", "theme.txt");

    public static ThemePaletteState Palette { get; } = new();

    public static IReadOnlyList<CinemaThemeOption> ThemeOptions { get; } = Specs
        .Select(s => new CinemaThemeOption(s.Id, s.ShortName, s.DisplayName, s.Description, s.IconSymbol, s.Accent))
        .ToList();

    public static event Action<CinemaThemeId>? ThemeChanged;

    public static CinemaThemeOption GetOption(CinemaThemeId id)
        => ThemeOptions.FirstOrDefault(o => o.Id == id) ?? ThemeOptions[^1];

    public static void InitializeSavedTheme()
    {
        CinemaThemeId saved = CinemaThemeId.Original;
        try
        {
            if (File.Exists(PreferenceFilePath))
            {
                string raw = File.ReadAllText(PreferenceFilePath).Trim();
                if (Enum.TryParse(raw, ignoreCase: true, out CinemaThemeId parsed) && Enum.IsDefined(parsed))
                {
                    saved = parsed;
                }
            }
        }
        catch
        {
            // Bỏ qua lỗi đọc tệp cấu hình cục bộ và giữ giao diện Nguyên bản.
        }

        ApplyTheme(saved, savePreference: false);
    }

    public static void ApplyTheme(CinemaThemeId id, bool savePreference = true)
    {
        ThemeSpec spec = Specs.FirstOrDefault(s => s.Id == id) ?? Specs[^1];

        Color accentColor = ParseColor(spec.Accent);
        Color accentHoverColor = ParseColor(spec.AccentHover);

        Palette.CurrentThemeId = spec.Id;
        Palette.CurrentThemeDisplayName = spec.DisplayName;
        Palette.CurrentThemeIcon = spec.IconSymbol;
        Palette.AccentColor = accentColor;
        Palette.AccentHex = spec.Accent;
        Palette.DwmCaptionColorRef = spec.DwmCaptionColorRef;
        Palette.DwmBorderColorRef = spec.DwmBorderColorRef;

        Palette.BgDeepBrush = FreezeSolid(spec.BgDeep);
        Palette.BgBaseBrush = FreezeSolid(spec.BgBase);
        Palette.BgCardBrush = FreezeSolid(spec.BgCard);
        Palette.BgElevatedBrush = FreezeSolid(spec.BgElevated);
        Palette.BgHoverBrush = FreezeSolid(spec.BgHover);
        Palette.BgAltRowBrush = FreezeSolid(spec.BgAltRow);
        Palette.BgSelectedRowBrush = FreezeSolid(spec.BgSelectedRow);

        Palette.AccentBrush = FreezeSolid(spec.Accent);
        Palette.AccentHoverBrush = FreezeSolid(spec.AccentHover);
        Palette.AccentSoftBrush = FreezeSolid(spec.AccentSoft);
        Palette.AccentBorderBrush = FreezeSolid(spec.AccentBorder);
        Palette.AccentStrongBorderBrush = FreezeSolid(spec.AccentStrongBorder);
        Palette.AccentSelectionBrush = FreezeSolid(spec.AccentSelection);

        Palette.TextPrimaryBrush = FreezeSolid(spec.TextPrimary);
        Palette.TextSecondaryBrush = FreezeSolid(spec.TextSecondary);
        Palette.TextMutedBrush = FreezeSolid(spec.TextMuted);

        Palette.BorderHairlineBrush = FreezeSolid(spec.BorderHairline);
        Palette.BorderStrongBrush = FreezeSolid(spec.BorderStrong);
        Palette.AmbientWashBrush = BuildAmbientBrush(spec.AmbientStartHex, spec.AmbientMidHex);

        SyncWpfUiResources(accentColor, accentHoverColor);
        SyncOpenWindowsDwm();

        if (savePreference)
        {
            try
            {
                string? dir = Path.GetDirectoryName(PreferenceFilePath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(PreferenceFilePath, spec.Id.ToString());
            }
            catch
            {
                // Bỏ qua nếu môi trường chỉ đọc.
            }
        }

        ThemeChanged?.Invoke(spec.Id);
    }

    internal static SolidColorBrush FreezeSolid(string hex)
    {
        var brush = new SolidColorBrush(ParseColor(hex));
        brush.Freeze();
        return brush;
    }

    private static Color ParseColor(string hex)
        => (Color)ColorConverter.ConvertFromString(hex);

    private static Brush BuildAmbientBrush(string? startHex, string? midHex)
    {
        if (string.IsNullOrWhiteSpace(startHex))
        {
            return Brushes.Transparent;
        }

        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        brush.GradientStops.Add(new GradientStop(ParseColor(startHex), 0.0));
        if (!string.IsNullOrWhiteSpace(midHex))
        {
            brush.GradientStops.Add(new GradientStop(ParseColor(midHex), 0.35));
        }

        brush.GradientStops.Add(new GradientStop(Colors.Transparent, 0.78));
        brush.Freeze();
        return brush;
    }

    private static void SyncWpfUiResources(Color accentColor, Color accentHoverColor)
    {
        if (Application.Current is null)
        {
            return;
        }

        try
        {
            ApplicationAccentColorManager.Apply(accentColor, ApplicationTheme.Dark);
            ResourceDictionary res = Application.Current.Resources;
            res["SystemAccentColorPrimary"] = accentColor;
            res["SystemAccentColorPrimaryBrush"] = FreezeBrush(accentColor);
            res["SystemAccentColorSecondaryBrush"] = FreezeBrush(accentHoverColor);
            res["AccentFillColorDefaultBrush"] = FreezeBrush(accentColor);
            res["TextControlElevationBorderFocusedBrush"] = FreezeBrush(accentColor);
            res["TextControlBorderBrushFocused"] = FreezeBrush(accentColor);
        }
        catch
        {
            // Bỏ qua khi chạy unit test không có WPF Application.
        }
    }

    private static void SyncOpenWindowsDwm()
    {
        if (Application.Current is null)
        {
            return;
        }

        foreach (Window win in Application.Current.Windows)
        {
            App.RefreshWindowDarkTitleBar(win);
        }
    }

    private static SolidColorBrush FreezeBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
