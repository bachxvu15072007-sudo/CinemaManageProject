using System.Collections.ObjectModel;
using System.Globalization;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CinemaManageProject.ViewModels.Admin;

public sealed record PaymentBreakdownRow(
    string MethodKey,
    string MethodLabel,
    int OrderCount,
    decimal RevenueAmount,
    string RevenueText,
    string ShareText,
    double ShareRatio);

public sealed record MovieRevenueRow(
    int MovieId,
    string MovieTitle,
    int TicketCount,
    decimal RevenueAmount,
    string RevenueText,
    string TicketCountText,
    string ShareText);

/// <summary>
/// ViewModel tra cứu hóa đơn và phân tích doanh thu cho vai trò Admin (chỉ đọc).
/// </summary>
public sealed partial class AdminOrdersViewModel : ViewModelBase
{
    private static readonly string[] PaymentMethodOrder =
    [
        nameof(PaymentMethod.Cash),
        nameof(PaymentMethod.BankTransfer),
        nameof(PaymentMethod.Card),
        nameof(PaymentMethod.EWallet)
    ];
    private static readonly string[] SqlDateFormats =
    [
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-dd",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-ddTHH:mm:ss.fff"
    ];

    private List<AdminOrderSummaryRow> _allOrders = [];
    private Dictionary<int, IReadOnlyList<OrderTicketDetailRow>> _ticketsByOrder = [];
    private bool _isResetting;
    private bool _suppressOrderTickets;

    private decimal _filteredRevenue;
    private decimal _globalRevenue;
    private decimal _todayRevenue;
    private decimal _counterRevenue;
    private int _counterEffectiveCount;
    private decimal _selfServiceRevenue;
    private int _selfServiceEffectiveCount;
    private int _effectiveTicketsCount;
    private int _cancelledCount;
    private decimal _cancelledAmount;

    [ObservableProperty]
    private string _searchKeyword = string.Empty;

    [ObservableProperty]
    private SelectOption<string>? _selectedDateRangeOption;

    [ObservableProperty]
    private SelectOption<string>? _selectedChannelFilterOption;

    [ObservableProperty]
    private SelectOption<string>? _selectedPaymentFilterOption;

    [ObservableProperty]
    private SelectOption<string>? _selectedStatusFilterOption;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedOrder))]
    private AdminOrderSummaryRow? _selectedOrder;

    [ObservableProperty]
    private string _filteredRevenueText = "0đ";

    [ObservableProperty]
    private string _globalRevenueSubText = "Toàn rạp: 0đ • Hôm nay: 0đ";

    [ObservableProperty]
    private string _counterRevenueText = "0đ";

    [ObservableProperty]
    private string _counterOrdersSubText = "0 đơn hiệu lực";

    [ObservableProperty]
    private string _selfServiceRevenueText = "0đ";

    [ObservableProperty]
    private string _selfServiceOrdersSubText = "0 đơn hiệu lực";

    [ObservableProperty]
    private string _filteredOrdersTicketsText = "0 đơn • 0 vé hiệu lực";

    [ObservableProperty]
    private string _cancelledOrdersSubText = "0 đơn hủy (0đ)";

    [ObservableProperty]
    private string _resultCountText = "0 hóa đơn";

    [ObservableProperty]
    private string _dailyChartSubtitleText = "Chưa có dữ liệu doanh thu theo ngày";

    [ObservableProperty]
    private string _dailyChartMaxAxisText = "0đ";

    [ObservableProperty]
    private string _dailyChartMidAxisText = "0đ";

    [ObservableProperty]
    private string _donutCenterRevenueText = "0đ";

    [ObservableProperty]
    private string _donutCenterOrdersText = "0 đơn";

    public AdminOrdersViewModel()
    {
        DateRangeOptions =
        [
            new("All", "Tất cả thời gian"),
            new("Today", "Hôm nay"),
            new("Last7Days", "7 ngày gần đây"),
            new("Last30Days", "30 ngày gần đây")
        ];

        ChannelFilterOptions =
        [
            new("All", "Tất cả kênh"),
            new(nameof(BookingChannel.Counter), "Tại quầy"),
            new(nameof(BookingChannel.SelfService), "Tự đặt")
        ];

        PaymentFilterOptions =
        [
            new("All", "Tất cả PTTT"),
            new(nameof(PaymentMethod.Cash), "Tiền mặt"),
            new(nameof(PaymentMethod.BankTransfer), "Chuyển khoản"),
            new(nameof(PaymentMethod.Card), "Thẻ"),
            new(nameof(PaymentMethod.EWallet), "Ví điện tử")
        ];

        StatusFilterOptions =
        [
            new("All", "Tất cả trạng thái"),
            new(nameof(OrderStatus.Paid), "Đã thanh toán"),
            new(nameof(OrderStatus.PartiallyRefunded), "Hoàn một phần"),
            new(nameof(OrderStatus.Cancelled), "Đã hủy")
        ];

        _selectedDateRangeOption = DateRangeOptions[0];
        _selectedChannelFilterOption = ChannelFilterOptions[0];
        _selectedPaymentFilterOption = PaymentFilterOptions[0];
        _selectedStatusFilterOption = StatusFilterOptions[0];

        LoadData();
    }

    public IReadOnlyList<SelectOption<string>> DateRangeOptions { get; }
    public IReadOnlyList<SelectOption<string>> ChannelFilterOptions { get; }
    public IReadOnlyList<SelectOption<string>> PaymentFilterOptions { get; }
    public IReadOnlyList<SelectOption<string>> StatusFilterOptions { get; }

    public ObservableCollection<AdminOrderSummaryRow> Orders { get; } = [];
    public ObservableCollection<OrderTicketDetailRow> SelectedOrderTickets { get; } = [];
    public ObservableCollection<PaymentBreakdownRow> PaymentBreakdowns { get; } = [];
    public ObservableCollection<MovieRevenueRow> MovieRevenues { get; } = [];
    public ObservableCollection<DailyRevenueChartItem> DailyRevenueBars { get; } = [];
    public ObservableCollection<DonutChartSliceItem> PaymentDonutSlices { get; } = [];

    public bool HasSelectedOrder => SelectedOrder is not null;
    public bool HasNoOrders => Orders.Count == 0;
    public bool HasNoSelectedOrderTickets => SelectedOrderTickets.Count == 0;
    public bool HasNoMovieRevenues => MovieRevenues.Count == 0;
    public bool HasNoDailyRevenueChart => DailyRevenueBars.Count == 0;
    public bool HasNoPaymentDonut => !PaymentDonutSlices.Any(s => s.RevenueAmount > 0m);

    public string CurrentFilterSummaryText
    {
        get
        {
            List<string> parts =
            [
                SelectedDateRangeOption?.Label ?? "Tất cả thời gian",
                SelectedChannelFilterOption?.Label ?? "Tất cả kênh",
                SelectedPaymentFilterOption?.Label ?? "Tất cả PTTT",
                SelectedStatusFilterOption?.Label ?? "Tất cả trạng thái"
            ];

            string kw = (SearchKeyword ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(kw))
            {
                parts.Add($"Từ khóa: \"{kw}\"");
            }

            return string.Join(" · ", parts);
        }
    }

    partial void OnSearchKeywordChanged(string value)
    {
        if (!_isResetting)
        {
            ApplyFilters();
        }
    }

    partial void OnSelectedDateRangeOptionChanged(SelectOption<string>? value)
    {
        if (!_isResetting)
        {
            ApplyFilters();
        }
    }

    partial void OnSelectedChannelFilterOptionChanged(SelectOption<string>? value)
    {
        if (!_isResetting)
        {
            ApplyFilters();
        }
    }

    partial void OnSelectedPaymentFilterOptionChanged(SelectOption<string>? value)
    {
        if (!_isResetting)
        {
            ApplyFilters();
        }
    }

    partial void OnSelectedStatusFilterOptionChanged(SelectOption<string>? value)
    {
        if (!_isResetting)
        {
            ApplyFilters();
        }
    }

    partial void OnSelectedOrderChanged(AdminOrderSummaryRow? value)
    {
        if (!_suppressOrderTickets)
        {
            UpdateSelectedOrderTickets();
        }
    }

    public override void LoadData()
    {
        _allOrders = OrderData.LoadAllOrders();
        _ticketsByOrder = OrderData.LoadAllOrderTickets();
        ApplyFilters();
    }

    public void ResetFilters()
    {
        _isResetting = true;
        try
        {
            SearchKeyword = string.Empty;
            SelectedDateRangeOption = DateRangeOptions[0];
            SelectedChannelFilterOption = ChannelFilterOptions[0];
            SelectedPaymentFilterOption = PaymentFilterOptions[0];
            SelectedStatusFilterOption = StatusFilterOptions[0];
        }
        finally
        {
            _isResetting = false;
        }

        ApplyFilters();
    }

    private void ApplyFilters()
    {
        int? previousOrderId = SelectedOrder?.OrderId;
        string keyword = (SearchKeyword ?? string.Empty).Trim();
        string dateRange = SelectedDateRangeOption?.Value ?? "All";
        string channel = SelectedChannelFilterOption?.Value ?? "All";
        string payment = SelectedPaymentFilterOption?.Value ?? "All";
        string status = SelectedStatusFilterOption?.Value ?? "All";
        DateTime today = DateTime.Today;

        List<AdminOrderSummaryRow> filtered = [];
        foreach (AdminOrderSummaryRow order in _allOrders)
        {
            if (!MatchesDateRange(order.CreatedAtSql, dateRange, today))
            {
                continue;
            }

            if (channel != "All" && !string.Equals(order.BookingChannel, channel, StringComparison.Ordinal))
            {
                continue;
            }

            if (payment != "All" && !string.Equals(order.PaymentMethod, payment, StringComparison.Ordinal))
            {
                continue;
            }

            if (status != "All" && !string.Equals(order.Status, status, StringComparison.Ordinal))
            {
                continue;
            }

            if (!string.IsNullOrEmpty(keyword) && !MatchesKeyword(order, keyword))
            {
                continue;
            }

            filtered.Add(order);
        }

        Orders.Clear();
        foreach (AdminOrderSummaryRow order in filtered)
        {
            Orders.Add(order);
        }

        OnPropertyChanged(nameof(HasNoOrders));
        ResultCountText = $"{Orders.Count} hóa đơn";

        UpdateKpis(filtered, today);
        UpdatePaymentBreakdowns(filtered);
        UpdateMovieRevenues(filtered);
        UpdateCharts(filtered);

        AdminOrderSummaryRow? nextSelected = previousOrderId.HasValue
            ? Orders.FirstOrDefault(o => o.OrderId == previousOrderId.Value)
            : null;
        nextSelected ??= Orders.FirstOrDefault();

        _suppressOrderTickets = true;
        SelectedOrder = nextSelected;
        _suppressOrderTickets = false;
        UpdateSelectedOrderTickets();
    }

    private void UpdateKpis(List<AdminOrderSummaryRow> filtered, DateTime today)
    {
        decimal globalRevenue = 0m;
        decimal todayRevenue = 0m;
        foreach (AdminOrderSummaryRow order in _allOrders)
        {
            if (!order.IsRevenueEffective)
            {
                continue;
            }

            globalRevenue += order.TotalAmount;
            if (TryParseSqlDate(order.CreatedAtSql, out DateTime createdDate) && createdDate.Date == today)
            {
                todayRevenue += order.TotalAmount;
            }
        }

        GlobalRevenueSubText =
            $"Toàn rạp: {FormatHelper.FormatVnd(globalRevenue)} • Hôm nay: {FormatHelper.FormatVnd(todayRevenue)}";

        decimal filteredRevenue = 0m;
        decimal counterRevenue = 0m;
        int counterEffectiveCount = 0;
        decimal selfServiceRevenue = 0m;
        int selfServiceEffectiveCount = 0;
        int effectiveTicketsCount = 0;
        int cancelledCount = 0;
        decimal cancelledAmount = 0m;

        foreach (AdminOrderSummaryRow order in filtered)
        {
            if (order.IsRevenueEffective)
            {
                filteredRevenue += order.TotalAmount;
                effectiveTicketsCount += order.ActiveTicketsCount;

                if (order.BookingChannel == nameof(BookingChannel.Counter))
                {
                    counterRevenue += order.TotalAmount;
                    counterEffectiveCount++;
                }
                else if (order.BookingChannel == nameof(BookingChannel.SelfService))
                {
                    selfServiceRevenue += order.TotalAmount;
                    selfServiceEffectiveCount++;
                }
            }
            else if (order.IsCancelled)
            {
                cancelledCount++;
                // shortcut: đơn hủy toàn phần đã đặt TotalAmount/DiscountAmount = 0 nên cộng SubTotalAmount (giá gốc gồm cả phần từng đổi điểm); nâng cấp nếu thêm cột OriginalTotalAmount.
                cancelledAmount += order.TotalAmount > 0m ? order.TotalAmount : order.SubTotalAmount;
            }
        }

        _globalRevenue = globalRevenue;
        _todayRevenue = todayRevenue;
        _filteredRevenue = filteredRevenue;
        _counterRevenue = counterRevenue;
        _counterEffectiveCount = counterEffectiveCount;
        _selfServiceRevenue = selfServiceRevenue;
        _selfServiceEffectiveCount = selfServiceEffectiveCount;
        _effectiveTicketsCount = effectiveTicketsCount;
        _cancelledCount = cancelledCount;
        _cancelledAmount = cancelledAmount;

        FilteredRevenueText = FormatHelper.FormatVnd(filteredRevenue);
        CounterRevenueText = FormatHelper.FormatVnd(counterRevenue);
        CounterOrdersSubText = $"{counterEffectiveCount} đơn hiệu lực";
        SelfServiceRevenueText = FormatHelper.FormatVnd(selfServiceRevenue);
        SelfServiceOrdersSubText = $"{selfServiceEffectiveCount} đơn hiệu lực";
        FilteredOrdersTicketsText = $"{filtered.Count} đơn • {effectiveTicketsCount} vé hiệu lực";
        CancelledOrdersSubText = $"{cancelledCount} đơn hủy ({FormatHelper.FormatVnd(cancelledAmount)})";
    }

    public RevenueReportSnapshot BuildRevenueReportSnapshot()
    {
        List<RevenueReportPaymentRow> payRows = PaymentBreakdowns
            .Select(p => new RevenueReportPaymentRow(p.MethodLabel, p.OrderCount, p.RevenueAmount, p.ShareRatio))
            .ToList();

        List<RevenueReportDailyRow> dailyRows = DailyRevenueBars
            .Select(d => new RevenueReportDailyRow(d.FullDateLabel, d.OrderCount, d.RevenueAmount))
            .ToList();

        List<RevenueReportMovieRow> movieRows = MovieRevenues
            .Select(m => new RevenueReportMovieRow(m.MovieTitle, m.TicketCount, m.RevenueAmount, m.ShareText))
            .ToList();

        return new RevenueReportSnapshot(
            GeneratedAt: DateTime.Now,
            FilterSummary: CurrentFilterSummaryText,
            FilteredRevenue: _filteredRevenue,
            GlobalRevenue: _globalRevenue,
            TodayRevenue: _todayRevenue,
            CounterRevenue: _counterRevenue,
            CounterOrdersCount: _counterEffectiveCount,
            SelfServiceRevenue: _selfServiceRevenue,
            SelfServiceOrdersCount: _selfServiceEffectiveCount,
            TotalFilteredOrders: Orders.Count,
            EffectiveTicketsCount: _effectiveTicketsCount,
            CancelledOrdersCount: _cancelledCount,
            CancelledAmount: _cancelledAmount,
            PaymentBreakdowns: payRows,
            DailyRevenues: dailyRows,
            MovieRevenues: movieRows,
            Orders: Orders.ToList());
    }

    public PrintableReceiptData? BuildSelectedOrderReceipt()
    {
        if (SelectedOrder is null)
        {
            return null;
        }

        AdminOrderSummaryRow order = SelectedOrder;
        List<PrintableTicketData> tickets = SelectedOrderTickets
            .Select(t => new PrintableTicketData(
                TicketCode: t.TicketCode,
                OrderCode: order.OrderCode,
                MovieTitle: t.MovieTitle,
                AgeRating: "—",
                RoomName: t.RoomName,
                Format: "Suất chiếu rạp",
                SeatCode: t.SeatCode,
                SeatTypeDisplay: "Ghế rạp",
                StartTimeDisplay: t.ShowtimeDisplay,
                UnitPrice: t.UnitPrice,
                PaymentDisplay: order.PaymentDisplay,
                ChannelDisplay: order.BookingChannelDisplay,
                CustomerName: order.CustomerName,
                StatusDisplay: t.StatusDisplay))
            .ToList();

        return new PrintableReceiptData(
            OrderCode: order.OrderCode,
            CreatedAtDisplay: order.CreatedAtDisplay,
            StaffDisplay: order.StaffDisplay,
            CustomerDisplay: order.CustomerId.HasValue ? $"{order.CustomerName} ({order.CustomerPhone})" : order.CustomerName,
            PaymentDisplay: order.PaymentDisplay,
            ChannelDisplay: order.BookingChannelDisplay,
            StatusDisplay: order.StatusDisplay,
            SubTotalAmount: order.SubTotalAmount,
            PointsUsed: order.PointsUsed,
            DiscountAmount: order.DiscountAmount,
            TotalAmount: order.TotalAmount,
            IsCashPayment: order.HasCashDetails,
            CashReceived: order.CashReceived,
            ChangeAmount: order.ChangeAmount,
            Note: string.Equals(order.NoteText, "Không có ghi chú", StringComparison.Ordinal) ? null : order.NoteText,
            Tickets: tickets);
    }

    public void SetFeedbackMessage(string? successMessage = null, string? errorMessage = null)
    {
        SuccessMessage = successMessage;
        ErrorMessage = errorMessage;
    }

    private void UpdateCharts(List<AdminOrderSummaryRow> filtered)
    {
        List<(DateOnly Date, decimal Amount)> datedOrders = [];
        int effectiveOrderCount = 0;
        decimal effectiveTotal = 0m;

        foreach (AdminOrderSummaryRow order in filtered)
        {
            if (!order.IsRevenueEffective)
            {
                continue;
            }

            effectiveOrderCount++;
            effectiveTotal += order.TotalAmount;

            if (TryParseSqlDate(order.CreatedAtSql, out DateTime parsed))
            {
                datedOrders.Add((DateOnly.FromDateTime(parsed), order.TotalAmount));
            }
        }

        List<DailyRevenueChartItem> bars = ChartGeometryHelper.BuildDailyRevenueBars(
            datedOrders,
            out decimal maxDaily,
            out int totalDays,
            peakBarColorHex: ThemeHelper.Palette.AccentHex);

        DailyRevenueBars.Clear();
        foreach (DailyRevenueChartItem bar in bars)
        {
            DailyRevenueBars.Add(bar);
        }

        DailyChartMaxAxisText = ChartGeometryHelper.FormatCompactVnd(maxDaily);
        DailyChartMidAxisText = ChartGeometryHelper.FormatCompactVnd(maxDaily / 2m);

        DailyRevenueChartItem? peak = bars.FirstOrDefault(b => b.IsPeak);
        DailyChartSubtitleText = peak is null
            ? "Không có hóa đơn hiệu lực trong khoảng lọc hiện tại"
            : totalDays > ChartGeometryHelper.MaxVisibleDailyBars
                ? $"{bars.Count}/{totalDays} ngày gần nhất • Cao nhất: {peak.ShortDateLabel} ({peak.RevenueText})"
                : $"{bars.Count} ngày có doanh thu • Cao nhất: {peak.ShortDateLabel} ({peak.RevenueText})";

        List<DonutChartSliceItem> slices = ChartGeometryHelper.BuildPaymentDonutSlices(
            PaymentBreakdowns
                .Select(p => (p.MethodKey, p.MethodLabel, p.OrderCount, p.RevenueAmount, p.ShareText, p.ShareRatio))
                .ToList());

        PaymentDonutSlices.Clear();
        foreach (DonutChartSliceItem slice in slices)
        {
            PaymentDonutSlices.Add(slice);
        }

        DonutCenterRevenueText = ChartGeometryHelper.FormatCompactVnd(effectiveTotal);
        DonutCenterOrdersText = $"{effectiveOrderCount} đơn";

        OnPropertyChanged(nameof(HasNoDailyRevenueChart));
        OnPropertyChanged(nameof(HasNoPaymentDonut));
    }

    private void UpdatePaymentBreakdowns(List<AdminOrderSummaryRow> filtered)
    {
        List<AdminOrderSummaryRow> effectiveOrders = filtered.Where(o => o.IsRevenueEffective).ToList();
        decimal totalRevenue = effectiveOrders.Sum(o => o.TotalAmount);

        PaymentBreakdowns.Clear();
        foreach (string methodKey in PaymentMethodOrder)
        {
            int count = 0;
            decimal revenue = 0m;
            foreach (AdminOrderSummaryRow order in effectiveOrders)
            {
                if (order.PaymentMethod == methodKey)
                {
                    count++;
                    revenue += order.TotalAmount;
                }
            }

            double shareRatio = totalRevenue > 0m
                ? Math.Clamp((double)(revenue / totalRevenue), 0.0, 1.0)
                : 0.0;

            PaymentBreakdowns.Add(new PaymentBreakdownRow(
                MethodKey: methodKey,
                MethodLabel: FormatHelper.FormatPaymentMethod(methodKey),
                OrderCount: count,
                RevenueAmount: revenue,
                RevenueText: FormatHelper.FormatVnd(revenue),
                ShareText: FormatPercent(shareRatio),
                ShareRatio: shareRatio));
        }
    }

    private void UpdateMovieRevenues(List<AdminOrderSummaryRow> filtered)
    {
        List<AdminOrderSummaryRow> effectiveOrders = filtered.Where(o => o.IsRevenueEffective).ToList();
        decimal totalFilteredRevenue = effectiveOrders.Sum(o => o.TotalAmount);

        Dictionary<int, (string Title, int TicketCount, decimal RawRevenue)> byMovie = [];

        foreach (AdminOrderSummaryRow order in effectiveOrders)
        {
            if (!_ticketsByOrder.TryGetValue(order.OrderId, out IReadOnlyList<OrderTicketDetailRow>? tickets))
            {
                continue;
            }

            List<OrderTicketDetailRow> activeTickets = tickets.Where(t => t.IsEffective).ToList();
            if (activeTickets.Count == 0)
            {
                continue;
            }

            decimal activeSub = activeTickets.Sum(t => t.UnitPrice);

            foreach (OrderTicketDetailRow ticket in activeTickets)
            {
                // Phân bổ theo tổng UnitPrice các vé chưa hủy (activeSub) để giữ chính xác Orders.TotalAmount
                // khi đơn vừa có DiscountAmount vừa có vé hủy một phần (PartiallyRefunded).
                decimal allocated = activeSub > 0m
                    ? (ticket.UnitPrice * order.TotalAmount) / activeSub
                    : ticket.UnitPrice;

                if (byMovie.TryGetValue(ticket.MovieId, out var acc))
                {
                    byMovie[ticket.MovieId] = (acc.Title, acc.TicketCount + 1, acc.RawRevenue + allocated);
                }
                else
                {
                    byMovie[ticket.MovieId] = (ticket.MovieTitle, 1, allocated);
                }
            }
        }

        List<MovieRevenueRow> rows = byMovie
            .Select(kvp =>
            {
                decimal roundedRevenue = Math.Round(kvp.Value.RawRevenue, 0, MidpointRounding.AwayFromZero);
                double shareRatio = totalFilteredRevenue > 0m
                    ? Math.Clamp((double)(roundedRevenue / totalFilteredRevenue), 0.0, 1.0)
                    : 0.0;

                return new MovieRevenueRow(
                    MovieId: kvp.Key,
                    MovieTitle: kvp.Value.Title,
                    TicketCount: kvp.Value.TicketCount,
                    RevenueAmount: roundedRevenue,
                    RevenueText: FormatHelper.FormatVnd(roundedRevenue),
                    TicketCountText: $"{kvp.Value.TicketCount} vé",
                    ShareText: FormatPercent(shareRatio));
            })
            .OrderByDescending(r => r.RevenueAmount)
            .ThenByDescending(r => r.TicketCount)
            .ThenBy(r => r.MovieTitle, StringComparer.OrdinalIgnoreCase)
            .ToList();

        MovieRevenues.Clear();
        foreach (MovieRevenueRow row in rows)
        {
            MovieRevenues.Add(row);
        }

        OnPropertyChanged(nameof(HasNoMovieRevenues));
    }

    private void UpdateSelectedOrderTickets()
    {
        SelectedOrderTickets.Clear();
        if (SelectedOrder is not null &&
            _ticketsByOrder.TryGetValue(SelectedOrder.OrderId, out IReadOnlyList<OrderTicketDetailRow>? tickets))
        {
            foreach (OrderTicketDetailRow ticket in tickets)
            {
                SelectedOrderTickets.Add(ticket);
            }
        }

        OnPropertyChanged(nameof(HasNoSelectedOrderTickets));
    }

    private static bool MatchesDateRange(string createdAtSql, string rangeKey, DateTime today)
    {
        if (rangeKey == "All")
        {
            return true;
        }

        if (!TryParseSqlDate(createdAtSql, out DateTime parsed))
        {
            return false;
        }

        DateTime localDate = parsed.Date;
        return rangeKey switch
        {
            "Today" => localDate == today,
            "Last7Days" => localDate >= today.AddDays(-6),
            "Last30Days" => localDate >= today.AddDays(-29),
            _ => true
        };
    }

    private static bool MatchesKeyword(AdminOrderSummaryRow order, string keyword)
    {
        bool hasRealNote = !string.IsNullOrWhiteSpace(order.NoteText)
            && !string.Equals(order.NoteText, "Không có ghi chú", StringComparison.Ordinal);

        return order.OrderCode.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || order.CustomerName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || order.CustomerPhone.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || order.StaffDisplay.Contains(keyword, StringComparison.OrdinalIgnoreCase)
            || (hasRealNote && order.NoteText.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    private static bool TryParseSqlDate(string value, out DateTime parsed)
    {
        if (DateTime.TryParseExact(
                value,
                SqlDateFormats,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out parsed))
        {
            return true;
        }

        return DateTime.TryParse(
            value,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal,
            out parsed);
    }

    private static string FormatPercent(double ratio)
    {
        double pct = Math.Round(ratio * 100.0, 1, MidpointRounding.AwayFromZero);
        return $"{pct.ToString("0.#", CultureInfo.InvariantCulture)}%";
    }
}
