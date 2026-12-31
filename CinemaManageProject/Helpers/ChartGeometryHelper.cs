using System.Globalization;
using System.Windows;
using System.Windows.Media;
using CinemaManageProject.Models;

namespace CinemaManageProject.Helpers;

/// <summary>
/// Một cột dữ liệu trên biểu đồ doanh thu theo ngày (tự vẽ WPF Vector).
/// </summary>
public sealed record DailyRevenueChartItem(
    DateOnly Date,
    string ShortDateLabel,
    string FullDateLabel,
    int OrderCount,
    decimal RevenueAmount,
    string RevenueText,
    string CompactAmountText,
    double BarHeight,
    bool IsPeak,
    string BarFillHex,
    string ToolTipText);

/// <summary>
/// Một cung dữ liệu trên biểu đồ Donut cơ cấu phương thức thanh toán.
/// </summary>
public sealed record DonutChartSliceItem(
    string MethodKey,
    string MethodLabel,
    int OrderCount,
    decimal RevenueAmount,
    string RevenueText,
    string ShareText,
    double ShareRatio,
    string ColorHex,
    Geometry? ArcGeometry,
    string ToolTipText);

/// <summary>
/// Tính toán tọa độ cột và hình học cung tròn WPF Vector (0 NuGet) cho biểu đồ doanh thu &amp; PTTT.
/// </summary>
public static class ChartGeometryHelper
{
    public const double BarChartMaxHeight = 132d;
    public const double DonutSize = 156d;
    public const double DonutCenter = DonutSize / 2d;
    public const double DonutRadius = 58d;
    public const double DonutStrokeThickness = 22d;
    public const int MaxVisibleDailyBars = 14;

    public const string PeakBarColorHex = "#E5A93C";
    public const string NormalBarColorHex = "#5D564B";

    public static string GetPaymentColorHex(string methodKey) => methodKey switch
    {
        nameof(PaymentMethod.Cash) => "#E5A93C",
        nameof(PaymentMethod.BankTransfer) => "#4CC38A",
        nameof(PaymentMethod.EWallet) => "#5B9BD5",
        nameof(PaymentMethod.Card) => "#C97A57",
        _ => "#948D82"
    };

    /// <summary>
    /// Tổng hợp danh sách cột doanh thu theo ngày (giữ tối đa 14 ngày phát sinh gần nhất) kèm chiều cao pixel.
    /// </summary>
    public static List<DailyRevenueChartItem> BuildDailyRevenueBars(
        IEnumerable<(DateOnly Date, decimal Amount)> effectiveOrders,
        out decimal maxDailyRevenue,
        out int totalDistinctDays,
        string? peakBarColorHex = null)
    {
        string peakHex = string.IsNullOrWhiteSpace(peakBarColorHex) ? PeakBarColorHex : peakBarColorHex;
        List<(DateOnly Date, int Count, decimal Revenue)> grouped = effectiveOrders
            .GroupBy(x => x.Date)
            .Select(g => (Date: g.Key, Count: g.Count(), Revenue: g.Sum(x => x.Amount)))
            .OrderBy(x => x.Date)
            .ToList();

        totalDistinctDays = grouped.Count;
        if (grouped.Count == 0)
        {
            maxDailyRevenue = 0m;
            return [];
        }

        if (grouped.Count > MaxVisibleDailyBars)
        {
            grouped = grouped.Skip(grouped.Count - MaxVisibleDailyBars).ToList();
        }

        maxDailyRevenue = grouped.Max(x => x.Revenue);
        decimal peakValue = maxDailyRevenue;

        List<DailyRevenueChartItem> bars = [];
        foreach ((DateOnly date, int count, decimal revenue) in grouped)
        {
            bool isPeak = peakValue > 0m && revenue == peakValue;
            double ratio = peakValue > 0m ? (double)(revenue / peakValue) : 0d;
            double barHeight = revenue > 0m
                ? Math.Max(8d, Math.Round(ratio * BarChartMaxHeight, 1, MidpointRounding.AwayFromZero))
                : 2d;

            string shortDate = date.ToString("dd/MM", CultureInfo.InvariantCulture);
            string fullDate = date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            string revenueText = FormatHelper.FormatVnd(revenue);
            string compactText = FormatCompactVnd(revenue);
            string tooltip = $"{fullDate} • {count} đơn hiệu lực • {revenueText}";

            bars.Add(new DailyRevenueChartItem(
                Date: date,
                ShortDateLabel: shortDate,
                FullDateLabel: fullDate,
                OrderCount: count,
                RevenueAmount: revenue,
                RevenueText: revenueText,
                CompactAmountText: compactText,
                BarHeight: barHeight,
                IsPeak: isPeak,
                BarFillHex: isPeak ? peakHex : NormalBarColorHex,
                ToolTipText: tooltip));
        }

        return bars;
    }

    /// <summary>
    /// Tạo danh sách cung hình học WPF đóng băng (frozen) cho biểu đồ Donut cơ cấu phương thức thanh toán.
    /// </summary>
    public static List<DonutChartSliceItem> BuildPaymentDonutSlices(
        IReadOnlyList<(string MethodKey, string MethodLabel, int OrderCount, decimal RevenueAmount, string ShareText, double ShareRatio)> breakdowns)
    {
        int nonZeroCount = breakdowns.Count(b => b.RevenueAmount > 0m);
        double gapDegrees = nonZeroCount >= 2 ? 2.4d : 0d;

        List<DonutChartSliceItem> result = [];
        double currentAngle = 0d;

        foreach (var item in breakdowns)
        {
            string colorHex = GetPaymentColorHex(item.MethodKey);
            string revenueText = FormatHelper.FormatVnd(item.RevenueAmount);
            string tooltip = $"{item.MethodLabel}: {item.OrderCount} đơn ({item.ShareText}) • {revenueText}";

            Geometry? geometry = null;
            if (item.RevenueAmount > 0m && item.ShareRatio > 0d)
            {
                double rawSweep = Math.Clamp(item.ShareRatio * 360d, 0d, 360d);
                double drawSweep = gapDegrees > 0d
                    ? Math.Max(1.2d, rawSweep - gapDegrees)
                    : rawSweep;
                double drawStart = currentAngle + (gapDegrees / 2d);

                geometry = BuildArcGeometry(DonutCenter, DonutCenter, DonutRadius, drawStart, drawSweep);
                currentAngle += rawSweep;
            }

            result.Add(new DonutChartSliceItem(
                MethodKey: item.MethodKey,
                MethodLabel: item.MethodLabel,
                OrderCount: item.OrderCount,
                RevenueAmount: item.RevenueAmount,
                RevenueText: revenueText,
                ShareText: item.ShareText,
                ShareRatio: item.ShareRatio,
                ColorHex: colorHex,
                ArcGeometry: geometry,
                ToolTipText: tooltip));
        }

        return result;
    }

    /// <summary>
    /// Dựng StreamGeometry cung tròn theo góc độ (0 độ ở đỉnh 12 giờ, theo chiều kim đồng hồ).
    /// </summary>
    public static Geometry BuildArcGeometry(double centerX, double centerY, double radius, double startAngleDeg, double sweepAngleDeg)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            if (sweepAngleDeg >= 359.95d)
            {
                Point top = PointOnCircle(centerX, centerY, radius, 0d);
                Point bottom = PointOnCircle(centerX, centerY, radius, 180d);
                Size arcSize = new(radius, radius);

                ctx.BeginFigure(top, isFilled: false, isClosed: false);
                ctx.ArcTo(bottom, arcSize, 0d, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
                ctx.ArcTo(top, arcSize, 0d, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
            }
            else
            {
                Point start = PointOnCircle(centerX, centerY, radius, startAngleDeg);
                Point end = PointOnCircle(centerX, centerY, radius, startAngleDeg + sweepAngleDeg);
                bool isLargeArc = sweepAngleDeg > 180d;

                ctx.BeginFigure(start, isFilled: false, isClosed: false);
                ctx.ArcTo(end, new Size(radius, radius), 0d, isLargeArc, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    public static string FormatCompactVnd(decimal amount)
    {
        if (amount >= 1_000_000m)
        {
            decimal millions = amount / 1_000_000m;
            return $"{millions.ToString("0.#", CultureInfo.InvariantCulture)}tr";
        }

        if (amount >= 1_000m)
        {
            decimal thousands = amount / 1_000m;
            return $"{thousands.ToString("0.#", CultureInfo.InvariantCulture)}k";
        }

        return $"{amount.ToString("0", CultureInfo.InvariantCulture)}đ";
    }

    private static Point PointOnCircle(double cx, double cy, double r, double angleDeg)
    {
        double rad = (angleDeg - 90d) * Math.PI / 180d;
        return new Point(cx + (r * Math.Cos(rad)), cy + (r * Math.Sin(rad)));
    }
}
