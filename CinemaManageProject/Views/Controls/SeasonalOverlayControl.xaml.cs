using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using CinemaManageProject.Helpers;

namespace CinemaManageProject.Views.Controls;

/// <summary>
/// Lớp trang trí 4 mùa có hoạt ảnh nhẹ (Xuân anh đào, Hạ nắng &amp; sóng biển, Thu lá phong, Đông tuyết &amp; băng).
/// Giao diện Nguyên bản (#5) để trống hoàn toàn. Luôn đặt IsHitTestVisible=False để không cản thao tác chuột.
/// </summary>
public partial class SeasonalOverlayControl : UserControl
{
    private readonly List<Storyboard> _activeStoryboards = [];
    private CinemaThemeId _renderedTheme = (CinemaThemeId)(-1);
    private double _lastWidth;
    private double _lastHeight;

    private static readonly Geometry SakuraPetalGeo = FrozenGeo(
        "M0,0 C-5,-7 -8,-15 0,-18 C8,-15 5,-7 0,0 Z");

    private static readonly Geometry MapleLeafGeo = FrozenGeo(
        "M0,12 L0,5 L-4,6 L-3,2 L-10,1 L-7,-1 L-9,-5 L-4,-4 L-3,-8 L0,-5 L0,-11 L2,-7 L3,-8 L4,-4 L9,-5 L7,-1 L10,1 L3,2 L4,6 L0,5 Z");

    private static readonly Geometry SnowflakeGeo = FrozenGeo(
        "M0,-10 L0,10 M-8.66,-5 L8.66,5 M-8.66,5 L8.66,-5 " +
        "M-2,-7 L0,-5 L2,-7 M-2,7 L0,5 L2,7 " +
        "M-6.8,-1.8 L-4.3,-2.5 L-5.1,-5.0 M6.8,1.8 L4.3,2.5 L5.1,5.0 " +
        "M-5.1,5.0 L-4.3,2.5 L-6.8,1.8 M5.1,-5.0 L4.3,-2.5 L6.8,-1.8");

    public SeasonalOverlayControl()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        SizeChanged += OnSizeChanged;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ThemeHelper.ThemeChanged -= OnThemeChanged;
        ThemeHelper.ThemeChanged += OnThemeChanged;
        Rebuild(force: true);
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ThemeHelper.ThemeChanged -= OnThemeChanged;
        ClearLayer();
    }

    private void OnThemeChanged(CinemaThemeId themeId)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => Rebuild(force: true));
            return;
        }

        Rebuild(force: true);
    }

    private void OnSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        if (Math.Abs(ActualWidth - _lastWidth) < 28 && Math.Abs(ActualHeight - _lastHeight) < 28)
        {
            return;
        }

        Rebuild(force: false);
    }

    private void ClearLayer()
    {
        foreach (Storyboard sb in _activeStoryboards)
        {
            try
            {
                sb.Stop(this);
            }
            catch
            {
                // Bỏ qua nếu đối tượng đã rời visual tree.
            }
        }

        _activeStoryboards.Clear();
        CornerLayer.Children.Clear();
        DecorCanvas.Children.Clear();
    }

    private void Rebuild(bool force)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        CinemaThemeId theme = ThemeHelper.Palette.CurrentThemeId;

        if (!force && theme == _renderedTheme && Math.Abs(w - _lastWidth) < 28 && Math.Abs(h - _lastHeight) < 28)
        {
            return;
        }

        _renderedTheme = theme;
        _lastWidth = w;
        _lastHeight = h;

        ClearLayer();

        if (w < 80 || h < 80 || theme == CinemaThemeId.Original)
        {
            return;
        }

        // Seed ổn định để bố cục góc luôn hài hòa giữa các lần đổi chủ đề.
        var rng = new Random(2026 + (int)theme * 97);

        switch (theme)
        {
            case CinemaThemeId.Spring:
                BuildSpring(w, h, rng);
                break;
            case CinemaThemeId.Summer:
                BuildSummer(w, h, rng);
                break;
            case CinemaThemeId.Autumn:
                BuildAutumn(w, h, rng);
                break;
            case CinemaThemeId.Winter:
                BuildWinter(w, h, rng);
                break;
        }
    }

    // ==================== XUÂN: CÀNH & HOA ANH ĐÀO RƠI ====================
    private void BuildSpring(double w, double h, Random rng)
    {
        // Cành anh đào góc trên trái
        var branchBrush = FreezeSolid("#8A5A6D", 0.34);
        var branchMain = new Path
        {
            Data = Geometry.Parse("M-8,18 C45,26 88,18 148,58 C182,80 212,72 238,88"),
            Stroke = branchBrush,
            StrokeThickness = 3.2,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        var branchTwig1 = new Path
        {
            Data = Geometry.Parse("M62,24 C84,48 92,70 112,86"),
            Stroke = branchBrush,
            StrokeThickness = 2.0,
            StrokeEndLineCap = PenLineCap.Round
        };
        var branchTwig2 = new Path
        {
            Data = Geometry.Parse("M126,45 C144,24 166,18 190,10"),
            Stroke = branchBrush,
            StrokeThickness = 1.8,
            StrokeEndLineCap = PenLineCap.Round
        };
        CornerLayer.Children.Add(branchMain);
        CornerLayer.Children.Add(branchTwig1);
        CornerLayer.Children.Add(branchTwig2);

        (double x, double y, double s, string hex, double op)[] blossoms =
        [
            (32, 22, 1.05, "#F9A8C9", 0.38),
            (68, 28, 0.85, "#FDE2EC", 0.34),
            (98, 62, 1.00, "#F472B6", 0.32),
            (132, 48, 0.90, "#FBCFE8", 0.35),
            (172, 18, 0.82, "#F9A8C9", 0.32),
            (184, 72, 1.10, "#F9A8C9", 0.36),
            (226, 84, 0.78, "#FDE2EC", 0.30),
            (114, 88, 0.72, "#FBCFE8", 0.28)
        ];
        foreach ((double x, double y, double s, string hex, double op) in blossoms)
        {
            Canvas flower = CreateSakuraFlower(s, hex, op);
            Canvas.SetLeft(flower, x);
            Canvas.SetTop(flower, y);
            CornerLayer.Children.Add(flower);
        }

        // Nhánh nhỏ góc dưới phải (nếu khung đủ rộng)
        if (w > 460 && h > 360)
        {
            var rBranch = new Path
            {
                Data = Geometry.Parse($"M{w + 10},{h - 32} C{w - 48},{h - 46} {w - 92},{h - 24} {w - 148},{h - 58}"),
                Stroke = branchBrush,
                StrokeThickness = 2.6,
                StrokeEndLineCap = PenLineCap.Round
            };
            CornerLayer.Children.Add(rBranch);

            Canvas f1 = CreateSakuraFlower(0.95, "#F9A8C9", 0.30);
            Canvas.SetLeft(f1, w - 58);
            Canvas.SetTop(f1, h - 42);
            CornerLayer.Children.Add(f1);

            Canvas f2 = CreateSakuraFlower(0.75, "#FDE2EC", 0.28);
            Canvas.SetLeft(f2, w - 122);
            Canvas.SetTop(f2, h - 48);
            CornerLayer.Children.Add(f2);
        }

        // 16 cánh hoa anh đào rơi chéo nhẹ
        string[] petalColors = ["#F9A8C9", "#FBCFE8", "#F472B6", "#FDE2EC"];
        int count = Math.Clamp((int)(w / 62), 10, 18);
        for (int i = 0; i < count; i++)
        {
            double scale = 0.42 + rng.NextDouble() * 0.48;
            var rotate = new RotateTransform(rng.Next(0, 360));
            var tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(scale, scale));
            tg.Children.Add(rotate);

            var petal = new Path
            {
                Data = SakuraPetalGeo,
                Fill = FreezeSolid(petalColors[rng.Next(petalColors.Length)], 0.34 + rng.NextDouble() * 0.28),
                RenderTransform = tg,
                RenderTransformOrigin = new Point(0.5, 0.5)
            };

            double startX = rng.NextDouble() * (w + 100) - 50;
            double endX = startX + 70 + rng.NextDouble() * 90;
            double startY = -30 - rng.NextDouble() * 140;
            double endY = h + 40;
            double duration = 10 + rng.NextDouble() * 9;
            double delay = -rng.NextDouble() * duration;

            Canvas.SetLeft(petal, startX);
            Canvas.SetTop(petal, startY);
            DecorCanvas.Children.Add(petal);

            StartDriftAnimation(petal, startX, endX, startY, endY, rotate, duration, delay, spinDegrees: 240 + rng.Next(180));
        }
    }

    private static Canvas CreateSakuraFlower(double scale, string hex, double opacity)
    {
        var canvas = new Canvas
        {
            Width = 36,
            Height = 36,
            RenderTransform = new ScaleTransform(scale, scale),
            RenderTransformOrigin = new Point(0.5, 0.5)
        };
        Brush petalBrush = FreezeSolid(hex, opacity);
        for (int i = 0; i < 5; i++)
        {
            var p = new Path
            {
                Data = SakuraPetalGeo,
                Fill = petalBrush,
                RenderTransform = new RotateTransform(i * 72),
                RenderTransformOrigin = new Point(0.5, 1.0)
            };
            Canvas.SetLeft(p, 0);
            Canvas.SetTop(p, 0);
            canvas.Children.Add(p);
        }

        var center = new Ellipse
        {
            Width = 6,
            Height = 6,
            Fill = FreezeSolid("#FDE68A", opacity + 0.12)
        };
        Canvas.SetLeft(center, -3);
        Canvas.SetTop(center, -3);
        canvas.Children.Add(center);
        return canvas;
    }

    // ==================== HẠ: TIA NẮNG, SÓNG BIỂN & BOKEH ====================
    private void BuildSummer(double w, double h, Random rng)
    {
        // Tia nắng xiên từ góc trên phải
        var beam1Grad = new LinearGradientBrush(
            Color.FromArgb(42, 0xFB, 0xE7, 0x9C),
            Color.FromArgb(0, 0x38, 0xBD, 0xF8),
            new Point(1, 0),
            new Point(0.15, 0.85));
        beam1Grad.Freeze();
        CornerLayer.Children.Add(new Polygon
        {
            Fill = beam1Grad,
            Points =
            [
                new Point(w * 0.58, 0),
                new Point(w * 0.82, 0),
                new Point(w * 0.25, h),
                new Point(w * 0.04, h)
            ]
        });

        var beam2Grad = new LinearGradientBrush(
            Color.FromArgb(32, 0x7D, 0xD3, 0xFC),
            Color.FromArgb(0, 0x38, 0xBD, 0xF8),
            new Point(1, 0),
            new Point(0.25, 0.9));
        beam2Grad.Freeze();
        CornerLayer.Children.Add(new Polygon
        {
            Fill = beam2Grad,
            Points =
            [
                new Point(w * 0.84, 0),
                new Point(w, 0),
                new Point(w * 0.62, h),
                new Point(w * 0.42, h)
            ]
        });

        // Vầng mặt trời mềm góc trên phải
        var sunGrad = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5)
        };
        sunGrad.GradientStops.Add(new GradientStop(Color.FromArgb(62, 0xFE, 0xF0, 0x8A), 0));
        sunGrad.GradientStops.Add(new GradientStop(Color.FromArgb(22, 0x38, 0xBD, 0xF8), 0.5));
        sunGrad.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        sunGrad.Freeze();
        var sun = new Ellipse { Width = 240, Height = 240, Fill = sunGrad };
        Canvas.SetLeft(sun, w - 120);
        Canvas.SetTop(sun, -120);
        CornerLayer.Children.Add(sun);

        // Hai lớp sóng biển dịu ở cạnh dưới
        var waveBack = new Path
        {
            Fill = FreezeSolid("#0EA5E9", 0.14),
            Data = Geometry.Parse(
                $"M0,{h} L0,{h - 42} " +
                $"C{w * 0.2},{h - 72} {w * 0.38},{h - 14} {w * 0.58},{h - 46} " +
                $"C{w * 0.78},{h - 78} {w * 0.9},{h - 28} {w},{h - 52} " +
                $"L{w},{h} Z")
        };
        var waveFront = new Path
        {
            Fill = FreezeSolid("#38BDF8", 0.11),
            Data = Geometry.Parse(
                $"M0,{h} L0,{h - 26} " +
                $"C{w * 0.25},{h - 4} {w * 0.45},{h - 52} {w * 0.72},{h - 22} " +
                $"C{w * 0.86},{h - 8} {w * 0.94},{h - 32} {w},{h - 20} " +
                $"L{w},{h} Z")
        };
        CornerLayer.Children.Add(waveBack);
        CornerLayer.Children.Add(waveFront);

        // 14 hạt bokeh ánh nắng lơ lửng
        string[] bokehColors = ["#BAE6FD", "#7DD3FC", "#FEF08A", "#38BDF8"];
        int count = Math.Clamp((int)(w / 68), 9, 16);
        for (int i = 0; i < count; i++)
        {
            double size = 8 + rng.NextDouble() * 20;
            var orb = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = FreezeSolid(bokehColors[rng.Next(bokehColors.Length)], 0.12 + rng.NextDouble() * 0.16)
            };
            double baseX = rng.NextDouble() * w;
            double baseY = rng.NextDouble() * h;
            Canvas.SetLeft(orb, baseX);
            Canvas.SetTop(orb, baseY);
            DecorCanvas.Children.Add(orb);

            double duration = 5.5 + rng.NextDouble() * 5.0;
            double delay = -rng.NextDouble() * duration;
            StartFloatAnimation(orb, baseY, baseY - 26 - rng.NextDouble() * 24, duration, delay);
        }
    }

    // ==================== THU: CÀNH & LÁ PHONG RƠI ====================
    private void BuildAutumn(double w, double h, Random rng)
    {
        var twigBrush = FreezeSolid("#8B5E3C", 0.36);
        CornerLayer.Children.Add(new Path
        {
            Data = Geometry.Parse("M-8,32 C52,20 105,36 168,14 C194,6 218,16 244,8"),
            Stroke = twigBrush,
            StrokeThickness = 2.8,
            StrokeEndLineCap = PenLineCap.Round
        });
        CornerLayer.Children.Add(new Path
        {
            Data = Geometry.Parse("M82,28 C102,52 126,64 150,78"),
            Stroke = twigBrush,
            StrokeThickness = 1.9,
            StrokeEndLineCap = PenLineCap.Round
        });

        (double x, double y, double s, double rot, string hex, double op)[] cluster =
        [
            (36, 28, 1.35, -24, "#EE8243", 0.38),
            (78, 22, 1.05, 18, "#F5B041", 0.36),
            (116, 56, 1.25, 42, "#D9534F", 0.34),
            (152, 24, 1.10, -14, "#E67E22", 0.35),
            (196, 16, 0.90, 28, "#F5B041", 0.30),
            (146, 78, 0.95, 65, "#C0392B", 0.30)
        ];
        foreach ((double x, double y, double s, double rot, string hex, double op) in cluster)
        {
            var leaf = CreateMapleLeaf(s, rot, hex, op);
            Canvas.SetLeft(leaf, x);
            Canvas.SetTop(leaf, y);
            CornerLayer.Children.Add(leaf);
        }

        // Góc dưới phải
        if (w > 460 && h > 360)
        {
            var l1 = CreateMapleLeaf(1.45, -32, "#D9534F", 0.26);
            Canvas.SetLeft(l1, w - 46);
            Canvas.SetTop(l1, h - 38);
            CornerLayer.Children.Add(l1);

            var l2 = CreateMapleLeaf(1.15, 22, "#EE8243", 0.28);
            Canvas.SetLeft(l2, w - 92);
            Canvas.SetTop(l2, h - 28);
            CornerLayer.Children.Add(l2);

            var l3 = CreateMapleLeaf(0.95, -8, "#F5B041", 0.25);
            Canvas.SetLeft(l3, w - 28);
            Canvas.SetTop(l3, h - 82);
            CornerLayer.Children.Add(l3);
        }

        // 15 lá phong rơi lắc lư
        string[] leafColors = ["#EE8243", "#D9534F", "#F5B041", "#E67E22", "#C05621"];
        int count = Math.Clamp((int)(w / 68), 9, 16);
        for (int i = 0; i < count; i++)
        {
            double scale = 0.55 + rng.NextDouble() * 0.55;
            var rotate = new RotateTransform(rng.Next(0, 360));
            var tg = new TransformGroup();
            tg.Children.Add(new ScaleTransform(scale, scale));
            tg.Children.Add(rotate);

            var leaf = new Path
            {
                Data = MapleLeafGeo,
                Fill = FreezeSolid(leafColors[rng.Next(leafColors.Length)], 0.30 + rng.NextDouble() * 0.24),
                RenderTransform = tg,
                RenderTransformOrigin = new Point(0.5, 0.5)
            };

            double startX = rng.NextDouble() * w;
            double endX = startX + (rng.NextDouble() * 110 - 30);
            double startY = -36 - rng.NextDouble() * 140;
            double endY = h + 40;
            double duration = 11 + rng.NextDouble() * 9;
            double delay = -rng.NextDouble() * duration;

            Canvas.SetLeft(leaf, startX);
            Canvas.SetTop(leaf, startY);
            DecorCanvas.Children.Add(leaf);

            StartDriftAnimation(leaf, startX, endX, startY, endY, rotate, duration, delay, spinDegrees: 180 + rng.Next(220));
        }
    }

    private static Path CreateMapleLeaf(double scale, double rotation, string hex, double opacity)
    {
        var tg = new TransformGroup();
        tg.Children.Add(new ScaleTransform(scale, scale));
        tg.Children.Add(new RotateTransform(rotation));
        return new Path
        {
            Data = MapleLeafGeo,
            Fill = FreezeSolid(hex, opacity),
            RenderTransform = tg,
            RenderTransformOrigin = new Point(0.5, 0.5)
        };
    }

    // ==================== ĐÔNG: TINH THỂ BĂNG & TUYẾT RƠI ====================
    private void BuildWinter(double w, double h, Random rng)
    {
        // Họa tiết tinh thể băng góc trên trái & trên phải
        var frostStroke = FreezeSolid("#A8D8FF", 0.24);
        var leftFrost = new Path
        {
            Data = Geometry.Parse(
                "M0,0 L120,0 M0,0 L0,120 M0,0 L92,92 " +
                "M45,0 L62,18 M0,45 L18,62 M48,48 L72,42 M48,48 L42,72 " +
                "M78,78 L98,70 M78,78 L70,98"),
            Stroke = frostStroke,
            StrokeThickness = 1.3,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        CornerLayer.Children.Add(leftFrost);

        var rightFrost = new Path
        {
            Data = Geometry.Parse(
                $"M{w},0 L{w - 110},0 M{w},0 L{w},110 M{w},0 L{w - 86},86 " +
                $"M{w - 42},0 L{w - 58},16 M{w},42 L{w - 16},58 M{w - 46},46 L{w - 70},40 M{w - 46},46 L{w - 40},70"),
            Stroke = frostStroke,
            StrokeThickness = 1.2,
            StrokeEndLineCap = PenLineCap.Round
        };
        CornerLayer.Children.Add(rightFrost);

        // Hoa tuyết lớn cố định mờ ở góc
        Path bigFlake1 = CreateSnowflake(2.1, "#BAE6FD", 0.24);
        Canvas.SetLeft(bigFlake1, 46);
        Canvas.SetTop(bigFlake1, 46);
        CornerLayer.Children.Add(bigFlake1);

        Path bigFlake2 = CreateSnowflake(1.5, "#E0F2FE", 0.20);
        Canvas.SetLeft(bigFlake2, w - 52);
        Canvas.SetTop(bigFlake2, 42);
        CornerLayer.Children.Add(bigFlake2);

        // 20 bông tuyết & tinh thể rơi êm
        int count = Math.Clamp((int)(w / 50), 12, 22);
        for (int i = 0; i < count; i++)
        {
            bool isCrystal = i % 3 == 0;
            UIElement flake;
            var rotate = new RotateTransform(rng.Next(0, 180));

            if (isCrystal)
            {
                double scale = 0.55 + rng.NextDouble() * 0.65;
                var tg = new TransformGroup();
                tg.Children.Add(new ScaleTransform(scale, scale));
                tg.Children.Add(rotate);
                flake = new Path
                {
                    Data = SnowflakeGeo,
                    Stroke = FreezeSolid(i % 2 == 0 ? "#E0F2FE" : "#8CC8FF", 0.34 + rng.NextDouble() * 0.25),
                    StrokeThickness = 1.15,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    RenderTransform = tg,
                    RenderTransformOrigin = new Point(0.5, 0.5)
                };
            }
            else
            {
                double size = 3 + rng.NextDouble() * 4.5;
                flake = new Ellipse
                {
                    Width = size,
                    Height = size,
                    Fill = FreezeSolid("#E8F4FF", 0.25 + rng.NextDouble() * 0.30)
                };
            }

            double startX = rng.NextDouble() * w;
            double endX = startX + (rng.NextDouble() * 64 - 32);
            double startY = -24 - rng.NextDouble() * 140;
            double endY = h + 30;
            double duration = 9 + rng.NextDouble() * 10;
            double delay = -rng.NextDouble() * duration;

            Canvas.SetLeft(flake, startX);
            Canvas.SetTop(flake, startY);
            DecorCanvas.Children.Add(flake);

            StartDriftAnimation(flake, startX, endX, startY, endY, isCrystal ? rotate : null, duration, delay, spinDegrees: 180);
        }
    }

    private static Path CreateSnowflake(double scale, string hex, double opacity)
        => new()
        {
            Data = SnowflakeGeo,
            Stroke = FreezeSolid(hex, opacity),
            StrokeThickness = 1.1,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            RenderTransform = new ScaleTransform(scale, scale),
            RenderTransformOrigin = new Point(0.5, 0.5)
        };

    // ==================== HOẠT ẢNH ====================
    private void StartDriftAnimation(
        UIElement target,
        double startX,
        double endX,
        double startY,
        double endY,
        RotateTransform? rotate,
        double durationSeconds,
        double beginSeconds,
        double spinDegrees)
    {
        var sb = new Storyboard
        {
            RepeatBehavior = RepeatBehavior.Forever,
            BeginTime = TimeSpan.FromSeconds(beginSeconds)
        };

        var fall = new DoubleAnimation(startY, endY, TimeSpan.FromSeconds(durationSeconds));
        Storyboard.SetTarget(fall, target);
        Storyboard.SetTargetProperty(fall, new PropertyPath(Canvas.TopProperty));
        sb.Children.Add(fall);

        var sway = new DoubleAnimation(startX, endX, TimeSpan.FromSeconds(durationSeconds))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(sway, target);
        Storyboard.SetTargetProperty(sway, new PropertyPath(Canvas.LeftProperty));
        sb.Children.Add(sway);

        if (rotate is not null)
        {
            double fromAngle = rotate.Angle;
            var spin = new DoubleAnimation(fromAngle, fromAngle + spinDegrees, TimeSpan.FromSeconds(durationSeconds));
            Storyboard.SetTarget(spin, target);
            Storyboard.SetTargetProperty(spin, new PropertyPath("(UIElement.RenderTransform).(TransformGroup.Children)[1].(RotateTransform.Angle)"));
            sb.Children.Add(spin);
        }

        _activeStoryboards.Add(sb);
        sb.Begin(this, isControllable: true);
    }

    private void StartFloatAnimation(
        UIElement target,
        double fromY,
        double toY,
        double durationSeconds,
        double beginSeconds)
    {
        var sb = new Storyboard
        {
            RepeatBehavior = RepeatBehavior.Forever,
            AutoReverse = true,
            BeginTime = TimeSpan.FromSeconds(beginSeconds)
        };

        var moveY = new DoubleAnimation(fromY, toY, TimeSpan.FromSeconds(durationSeconds))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(moveY, target);
        Storyboard.SetTargetProperty(moveY, new PropertyPath(Canvas.TopProperty));
        sb.Children.Add(moveY);

        var pulse = new DoubleAnimation(0.55, 1.0, TimeSpan.FromSeconds(durationSeconds * 0.8))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(pulse, target);
        Storyboard.SetTargetProperty(pulse, new PropertyPath(OpacityProperty));
        sb.Children.Add(pulse);

        _activeStoryboards.Add(sb);
        sb.Begin(this, isControllable: true);
    }

    private static SolidColorBrush FreezeSolid(string hex, double opacity)
    {
        var color = (Color)ColorConverter.ConvertFromString(hex);
        var brush = new SolidColorBrush(color) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }

    private static Geometry FrozenGeo(string data)
    {
        var geo = Geometry.Parse(data);
        geo.Freeze();
        return geo;
    }
}
