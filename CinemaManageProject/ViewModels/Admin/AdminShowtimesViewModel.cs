using System.Collections.ObjectModel;
using System.Globalization;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CinemaManageProject.ViewModels.Admin;

public sealed record WeeklyDayHeader(DateOnly Date, string ShortDay, string DateLabel, bool IsToday);

public sealed record WeeklyShowtimeChip(
    int ShowtimeId,
    string TimeLabel,
    string MovieTitle,
    string Format,
    string Status,
    string OccupancyText,
    bool IsOpenOrScheduled);

public sealed record WeeklyRoomDayCell(
    int RoomId,
    DateOnly Date,
    IReadOnlyList<WeeklyShowtimeChip> Chips);

public sealed record WeeklyRoomRow(
    int RoomId,
    string RoomName,
    string RoomTypeDisplay,
    IReadOnlyList<WeeklyRoomDayCell> DayCells);

/// <summary>
/// ViewModel Quản lý Lịch chiếu cho vai trò Admin (hỗ trợ cả Danh sách và Lưới tuần 7 ngày × 4 phòng, tùy chỉnh giá cơ bản).
/// </summary>
public sealed partial class AdminShowtimesViewModel : ViewModelBase
{
    private const int CleanupBufferMinutes = 15;
    private static readonly string[] DateFormats = ["dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd"];
    private static readonly string[] TimeFormats = ["HH:mm", "H:mm", "HH:mm:ss", "H:mm:ss"];

    private readonly List<AdminShowtimeItem> _allShowtimes = [];
    private int? _editingShowtimeId;
    private int _selectedActiveTicketsCount;
    private bool _suppressFilters;
    private bool _suppressFormSideEffects;

    [ObservableProperty]
    private string _searchKeyword = string.Empty;

    [ObservableProperty]
    private SelectOption<string?>? _selectedDateFilter;

    [ObservableProperty]
    private SelectOption<int?>? _selectedRoomFilter;

    [ObservableProperty]
    private SelectOption<string>? _selectedStatusFilterOption;

    [ObservableProperty]
    private string _resultCountText = "0 suất chiếu";

    [ObservableProperty]
    private string _summaryStatsText = string.Empty;

    private AdminShowtimeItem? _selectedShowtime;

    [ObservableProperty]
    private ShowtimeMovieOption? _selectedMovieOption;

    [ObservableProperty]
    private ShowtimeRoomOption? _selectedRoomOption;

    [ObservableProperty]
    private string _showDateText = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    [ObservableProperty]
    private string _startTimeText = "14:00";

    [ObservableProperty]
    private string _formatText = "2D Phụ đề";

    [ObservableProperty]
    private string _baseTicketPriceText = "80000";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsListView))]
    [NotifyPropertyChangedFor(nameof(ListViewTag))]
    [NotifyPropertyChangedFor(nameof(WeeklyViewTag))]
    private bool _isWeeklyView;

    [ObservableProperty]
    private DateOnly _weekStartDate = GetMonday(DateTime.Today);

    [ObservableProperty]
    private string _weekRangeLabel = string.Empty;

    [ObservableProperty]
    private SelectOption<string>? _selectedStatusOption;

    [ObservableProperty]
    private string _previewEndTimeText = "Chọn phim, ngày và giờ để xem giờ kết thúc (+15p dọn phòng).";

    [ObservableProperty]
    private string _previewPriceSummaryText = string.Empty;

    public AdminShowtimesViewModel()
    {
        StatusOptions =
        [
            new(nameof(ShowtimeStatus.OpenForSale), "Đang mở bán"),
            new(nameof(ShowtimeStatus.Scheduled), "Đã lên lịch"),
            new(nameof(ShowtimeStatus.Completed), "Đã chiếu"),
            new(nameof(ShowtimeStatus.Cancelled), "Đã hủy")
        ];
        StatusFilterOptions = [new("All", "Tất cả"), .. StatusOptions];

        _selectedStatusOption = StatusOptions[0];
        _selectedStatusFilterOption = StatusFilterOptions[0];
        LoadData();
    }

    public IReadOnlyList<SelectOption<string>> StatusOptions { get; }
    public IReadOnlyList<SelectOption<string>> StatusFilterOptions { get; }

    public ObservableCollection<AdminShowtimeItem> Showtimes { get; } = [];
    public ObservableCollection<ShowtimeMovieOption> MovieOptions { get; } = [];
    public ObservableCollection<ShowtimeRoomOption> RoomOptions { get; } = [];
    public ObservableCollection<SelectOption<string?>> DateFilterOptions { get; } = [];
    public ObservableCollection<SelectOption<int?>> RoomFilterOptions { get; } = [];
    public ObservableCollection<WeeklyDayHeader> WeeklyDayHeaders { get; } = [];
    public ObservableCollection<WeeklyRoomRow> WeeklyRoomRows { get; } = [];

    public bool IsListView => !IsWeeklyView;
    public string? ListViewTag => IsWeeklyView ? null : "Active";
    public string? WeeklyViewTag => IsWeeklyView ? "Active" : null;

    public AdminShowtimeItem? SelectedShowtime
    {
        get => _selectedShowtime;
        set
        {
            _selectedShowtime = value;
            OnPropertyChanged();
            if (!_suppressFormSideEffects && value is not null)
            {
                PopulateForm(value);
            }
        }
    }

    public bool IsEditMode => _editingShowtimeId.HasValue;
    public bool SelectedHasActiveTickets => _editingShowtimeId.HasValue && _selectedActiveTicketsCount > 0;
    public bool CanEditScheduleCore => !SelectedHasActiveTickets;
    public string FormHeaderText => IsEditMode ? "Chỉnh sửa suất chiếu" : "Thêm suất chiếu mới";
    public string FormModeBadge => IsEditMode ? $"Suất #{_editingShowtimeId}" : "Thêm mới";
    public string ActiveTicketsNoticeText => SelectedHasActiveTickets
        ? $"Suất chiếu đã có {_selectedActiveTicketsCount} vé hiệu lực — chỉ được cập nhật trạng thái (khóa đổi phim, phòng và giờ chiếu)."
        : string.Empty;
    public string StandardBasePriceDisplay => FormatHelper.FormatVnd(CurrentBasePrice());

    partial void OnSearchKeywordChanged(string value) { if (!_suppressFilters) ApplyFilter(); }
    partial void OnSelectedDateFilterChanged(SelectOption<string?>? value) { if (!_suppressFilters) ApplyFilter(); }
    partial void OnSelectedRoomFilterChanged(SelectOption<int?>? value) { if (!_suppressFilters) ApplyFilter(); }
    partial void OnSelectedStatusFilterOptionChanged(SelectOption<string>? value) { if (!_suppressFilters) ApplyFilter(); }

    partial void OnSelectedMovieOptionChanged(ShowtimeMovieOption? value)
    {
        if (_suppressFormSideEffects) return;
        UpdateSuggestedFormatIfNew();
        UpdatePreviews();
    }

    partial void OnSelectedRoomOptionChanged(ShowtimeRoomOption? value)
    {
        if (_suppressFormSideEffects) return;
        UpdateSuggestedFormatIfNew();
        UpdatePreviews();
    }

    partial void OnShowDateTextChanged(string value) { if (!_suppressFormSideEffects) UpdatePreviews(); }
    partial void OnStartTimeTextChanged(string value) { if (!_suppressFormSideEffects) UpdatePreviews(); }
    partial void OnBaseTicketPriceTextChanged(string value) { if (!_suppressFormSideEffects) UpdatePreviews(); }
    partial void OnWeekStartDateChanged(DateOnly value) => RebuildWeeklyGrid();

    public override void LoadData()
    {
        int? editingId = _editingShowtimeId;

        RefreshMovieAndRoomOptions();
        _allShowtimes.Clear();
        _allShowtimes.AddRange(ShowtimeData.LoadAllShowtimes());
        RefreshDateFilters();
        ApplyFilter();
        RebuildWeeklyGrid();

        if (editingId.HasValue && _allShowtimes.FirstOrDefault(s => s.ShowtimeId == editingId.Value) is { } matched)
        {
            _suppressFormSideEffects = true;
            SelectedShowtime = matched;
            _suppressFormSideEffects = false;
            PopulateForm(matched);
            return;
        }

        if (!IsEditMode)
        {
            ResetFormFields();
        }
    }

    public void ResetFilters()
    {
        _suppressFilters = true;
        try
        {
            SearchKeyword = string.Empty;
            SelectedDateFilter = DateFilterOptions.FirstOrDefault();
            SelectedRoomFilter = RoomFilterOptions.FirstOrDefault();
            SelectedStatusFilterOption = StatusFilterOptions[0];
        }
        finally
        {
            _suppressFilters = false;
        }

        ApplyFilter();
    }

    public void StartNewShowtime()
    {
        ClearMessages();
        SelectedShowtime = null;
        ResetFormFields();
    }

    public void ResetForm() => StartNewShowtime();

    public void SetViewMode(bool weekly) => IsWeeklyView = weekly;
    public void PreviousWeek() => WeekStartDate = WeekStartDate.AddDays(-7);
    public void CurrentWeek() => WeekStartDate = GetMonday(DateTime.Today);
    public void NextWeek() => WeekStartDate = WeekStartDate.AddDays(7);

    public void SelectShowtimeFromGrid(int showtimeId)
    {
        AdminShowtimeItem? matched = _allShowtimes.FirstOrDefault(s => s.ShowtimeId == showtimeId);
        if (matched is not null)
        {
            SelectedShowtime = matched;
        }
    }

    public void StartNewShowtimeForSlot(int roomId, DateOnly date)
    {
        ClearMessages();
        SelectedShowtime = null;
        ResetFormFields();
        _suppressFormSideEffects = true;
        try
        {
            SelectedRoomOption = RoomOptions.FirstOrDefault(r => r.RoomId == roomId) ?? FirstActiveRoom();
            ShowDateText = date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            StartTimeText = "14:00";
        }
        finally
        {
            _suppressFormSideEffects = false;
        }

        UpdateSuggestedFormatIfNew();
        UpdatePreviews();
    }

    public void SaveShowtime()
    {
        ClearMessages();
        if (!TryBuildSaveInput(out ShowtimeSaveInput? input, out string? movieTitle))
        {
            return;
        }

        bool wasEdit = _editingShowtimeId.HasValue;
        ShowtimeSaveResult result = ShowtimeData.SaveShowtime(_editingShowtimeId, input!);
        if (!result.Succeeded)
        {
            ErrorMessage = result.ErrorMessage ?? "Không thể lưu suất chiếu.";
            return;
        }

        _editingShowtimeId = result.ShowtimeId;
        LoadData();
        SuccessMessage = wasEdit
            ? $"Đã cập nhật suất chiếu #{result.ShowtimeId} ({movieTitle})."
            : $"Đã thêm suất chiếu mới \"{movieTitle}\".";
    }

    public bool CanDeleteSelectedShowtime(out string summary)
    {
        ClearMessages();
        if (!_editingShowtimeId.HasValue || SelectedShowtime is null)
        {
            summary = string.Empty;
            ErrorMessage = "Vui lòng chọn một suất chiếu trong danh sách để xóa.";
            return false;
        }

        summary = $"{SelectedShowtime.MovieTitle} ({SelectedShowtime.RoomName} • {SelectedShowtime.TimeRangeDisplay} ngày {SelectedShowtime.ShowDateDisplay})";
        int tickets = ShowtimeData.CountShowtimeTickets(_editingShowtimeId.Value);
        if (tickets > 0)
        {
            ErrorMessage = $"Suất chiếu này đã phát sinh {tickets} vé nên không thể xóa. Hãy đổi trạng thái sang Đã hủy (Cancelled).";
            return false;
        }

        return true;
    }

    public void DeleteSelectedShowtime()
    {
        if (!_editingShowtimeId.HasValue)
        {
            return;
        }

        int deletedId = _editingShowtimeId.Value;
        try
        {
            ShowtimeData.DeleteShowtime(deletedId);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể xóa suất chiếu (có thể vừa phát sinh vé): {ex.Message}";
            return;
        }

        SelectedShowtime = null;
        ResetFormFields();
        LoadData();
        SuccessMessage = $"Đã xóa suất chiếu #{deletedId}.";
    }

    private void RefreshMovieAndRoomOptions()
    {
        int? selectedMovieId = SelectedMovieOption?.MovieId;
        int? selectedRoomId = SelectedRoomOption?.RoomId;
        int? roomFilterId = SelectedRoomFilter?.Value;

        MovieOptions.Clear();
        foreach (ShowtimeMovieOption m in ShowtimeData.LoadMovieOptions())
        {
            MovieOptions.Add(m);
        }

        RoomOptions.Clear();
        RoomFilterOptions.Clear();
        RoomFilterOptions.Add(new(null, "Tất cả phòng"));
        foreach (ShowtimeRoomOption r in ShowtimeData.LoadRoomOptions())
        {
            RoomOptions.Add(r);
            RoomFilterOptions.Add(new(r.RoomId, r.Name));
        }

        _suppressFormSideEffects = true;
        SelectedMovieOption = selectedMovieId.HasValue
            ? MovieOptions.FirstOrDefault(m => m.MovieId == selectedMovieId.Value) ?? FirstSchedulableMovie()
            : FirstSchedulableMovie();
        SelectedRoomOption = selectedRoomId.HasValue
            ? RoomOptions.FirstOrDefault(r => r.RoomId == selectedRoomId.Value) ?? FirstActiveRoom()
            : FirstActiveRoom();
        _suppressFormSideEffects = false;

        _suppressFilters = true;
        SelectedRoomFilter = roomFilterId.HasValue
            ? RoomFilterOptions.FirstOrDefault(r => r.Value == roomFilterId.Value) ?? RoomFilterOptions[0]
            : RoomFilterOptions[0];
        _suppressFilters = false;
    }

    private void RefreshDateFilters()
    {
        string? activeDateSql = SelectedDateFilter?.Value;
        DateFilterOptions.Clear();
        DateFilterOptions.Add(new(null, "Tất cả ngày"));

        string todaySql = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        string tomorrowSql = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        foreach (string dateSql in _allShowtimes.Select(s => s.ShowDateSql).Distinct().OrderBy(d => d, StringComparer.Ordinal))
        {
            string display = DateOnly.TryParseExact(dateSql, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly parsed)
                ? parsed.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                : dateSql;

            string label = dateSql == todaySql
                ? $"Hôm nay ({display})"
                : dateSql == tomorrowSql
                    ? $"Ngày mai ({display})"
                    : display;

            DateFilterOptions.Add(new(dateSql, label));
        }

        _suppressFilters = true;
        SelectedDateFilter = !string.IsNullOrEmpty(activeDateSql)
            ? DateFilterOptions.FirstOrDefault(d => d.Value == activeDateSql) ?? DateFilterOptions[0]
            : DateFilterOptions[0];
        _suppressFilters = false;
    }

    private void ApplyFilter()
    {
        Showtimes.Clear();
        string keyword = (SearchKeyword ?? string.Empty).Trim();
        string? dateSql = SelectedDateFilter?.Value;
        int? roomId = SelectedRoomFilter?.Value;
        string status = SelectedStatusFilterOption?.Value ?? "All";

        foreach (AdminShowtimeItem item in _allShowtimes)
        {
            if (!string.IsNullOrEmpty(dateSql) && item.ShowDateSql != dateSql) continue;
            if (roomId.HasValue && item.RoomId != roomId.Value) continue;
            if (status != "All" && item.Status != status) continue;

            if (!string.IsNullOrEmpty(keyword)
                && !item.MovieTitle.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                && !item.RoomName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                && !item.Format.Contains(keyword, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Showtimes.Add(item);
        }

        ResultCountText = Showtimes.Count == _allShowtimes.Count
            ? $"{Showtimes.Count} suất chiếu"
            : $"{Showtimes.Count} / {_allShowtimes.Count} suất chiếu";

        int openCount = _allShowtimes.Count(s => s.Status is nameof(ShowtimeStatus.OpenForSale) or nameof(ShowtimeStatus.Scheduled));
        int completedCount = _allShowtimes.Count(s => s.Status == nameof(ShowtimeStatus.Completed));
        int upcomingTickets = _allShowtimes.Where(s => s.Status is nameof(ShowtimeStatus.OpenForSale) or nameof(ShowtimeStatus.Scheduled)).Sum(s => s.ActiveTicketsCount);
        SummaryStatsText = $"{openCount} sắp/mở bán • {completedCount} đã chiếu • {upcomingTickets} vé đặt trước";
    }

    private void PopulateForm(AdminShowtimeItem item)
    {
        ClearMessages();
        _editingShowtimeId = item.ShowtimeId;
        _selectedActiveTicketsCount = item.ActiveTicketsCount;

        _suppressFormSideEffects = true;
        try
        {
            SelectedMovieOption = MovieOptions.FirstOrDefault(m => m.MovieId == item.MovieId);
            SelectedRoomOption = RoomOptions.FirstOrDefault(r => r.RoomId == item.RoomId);

            if (DateTime.TryParseExact(item.StartTimeSql, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime startDt))
            {
                ShowDateText = startDt.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                StartTimeText = startDt.ToString("HH:mm", CultureInfo.InvariantCulture);
            }

            FormatText = item.Format;
            BaseTicketPriceText = item.BaseTicketPrice.ToString("0", CultureInfo.InvariantCulture);
            SelectedStatusOption = StatusOptions.FirstOrDefault(s => s.Value == item.Status) ?? StatusOptions[0];
        }
        finally
        {
            _suppressFormSideEffects = false;
        }

        NotifyModeChanged();
        UpdatePreviews();
    }

    private void ResetFormFields()
    {
        _editingShowtimeId = null;
        _selectedActiveTicketsCount = 0;

        _suppressFormSideEffects = true;
        try
        {
            SelectedMovieOption = FirstSchedulableMovie();
            SelectedRoomOption = FirstActiveRoom();
            ShowDateText = DateTime.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            StartTimeText = "14:00";
            BaseTicketPriceText = ShowtimeData.StandardBaseTicketPrice.ToString("0", CultureInfo.InvariantCulture);
            SelectedStatusOption = StatusOptions[0];
        }
        finally
        {
            _suppressFormSideEffects = false;
        }

        UpdateSuggestedFormatIfNew();
        NotifyModeChanged();
        UpdatePreviews();
    }

    private bool TryBuildSaveInput(out ShowtimeSaveInput? input, out string? movieTitle)
    {
        input = null;
        movieTitle = SelectedMovieOption?.Title;

        if (SelectedMovieOption is null) { ErrorMessage = "Vui lòng chọn phim chiếu."; return false; }
        if (SelectedRoomOption is null) { ErrorMessage = "Vui lòng chọn phòng chiếu."; return false; }

        if (!DateOnly.TryParseExact((ShowDateText ?? string.Empty).Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly showDate))
        {
            ErrorMessage = "Ngày chiếu không hợp lệ (hãy nhập dạng dd/MM/yyyy hoặc yyyy-MM-dd).";
            return false;
        }

        if (!TimeOnly.TryParseExact((StartTimeText ?? string.Empty).Trim(), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly startTime))
        {
            ErrorMessage = "Giờ bắt đầu không hợp lệ (hãy nhập dạng HH:mm, ví dụ 14:30).";
            return false;
        }

        string format = (FormatText ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(format) || format.Length > 50)
        {
            ErrorMessage = "Định dạng chiếu không được để trống và tối đa 50 ký tự.";
            return false;
        }

        if (!TryParseBasePrice(out decimal basePrice))
        {
            ErrorMessage = "Giá vé cơ bản phải là số nguyên hoặc số thập phân không âm (ví dụ: 80000 hoặc 95000).";
            return false;
        }

        DateTime startDt = showDate.ToDateTime(startTime);
        DateTime endDt = startDt.AddMinutes(SelectedMovieOption.DurationMinutes + CleanupBufferMinutes);

        input = new ShowtimeSaveInput(
            SelectedMovieOption.MovieId,
            SelectedRoomOption.RoomId,
            startDt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            endDt.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
            basePrice,
            format,
            SelectedStatusOption?.Value ?? nameof(ShowtimeStatus.OpenForSale),
            App.CurrentUser?.UserId ?? 1);
        return true;
    }

    private void UpdateSuggestedFormatIfNew()
    {
        if (_suppressFormSideEffects || IsEditMode || SelectedMovieOption is null || SelectedRoomOption is null)
        {
            return;
        }

        FormatText = ShowtimeData.SuggestFormat(SelectedRoomOption.RoomType, SelectedMovieOption.Language);
    }

    private void UpdatePreviews()
    {
        if (SelectedMovieOption is not null
            && DateOnly.TryParseExact((ShowDateText ?? string.Empty).Trim(), DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly d)
            && TimeOnly.TryParseExact((StartTimeText ?? string.Empty).Trim(), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out TimeOnly t))
        {
            DateTime startDt = d.ToDateTime(t);
            DateTime endDt = startDt.AddMinutes(SelectedMovieOption.DurationMinutes + CleanupBufferMinutes);
            PreviewEndTimeText = $"{endDt:HH:mm dd/MM/yyyy} ({SelectedMovieOption.DurationMinutes}p phim + {CleanupBufferMinutes}p dọn phòng)";
        }
        else
        {
            PreviewEndTimeText = "Nhập đúng ngày (dd/MM/yyyy) và giờ (HH:mm) để tính giờ kết thúc (+15p dọn phòng).";
        }

        decimal basePrice = CurrentBasePrice();
        if (SelectedRoomOption is not null)
        {
            decimal stdPrice = (basePrice + SelectedRoomOption.BasePriceSurcharge) * 1.00m;
            decimal vipPrice = (basePrice + SelectedRoomOption.BasePriceSurcharge) * 1.25m;
            decimal couplePrice = (basePrice + SelectedRoomOption.BasePriceSurcharge) * 2.00m;
            string surchargeLabel = SelectedRoomOption.BasePriceSurcharge > 0
                ? $"+{FormatHelper.FormatVnd(SelectedRoomOption.BasePriceSurcharge)}"
                : "0đ";

            PreviewPriceSummaryText = $"Theo loại phòng ({SelectedRoomOption.RoomTypeDisplay}, phụ thu {surchargeLabel}) • Ghế Thường: {FormatHelper.FormatVnd(stdPrice)} • VIP: {FormatHelper.FormatVnd(vipPrice)} • Đôi: {FormatHelper.FormatVnd(couplePrice)}";
        }
        else
        {
            PreviewPriceSummaryText = "Chọn phòng chiếu để xem bảng giá vé theo hạng ghế.";
        }
    }

    private bool TryParseBasePrice(out decimal price)
    {
        string raw = (BaseTicketPriceText ?? string.Empty).Trim().Replace(".", string.Empty).Replace(",", string.Empty);
        if (decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed) && parsed >= 0m)
        {
            price = Math.Round(parsed, 0, MidpointRounding.AwayFromZero);
            return true;
        }

        price = ShowtimeData.StandardBaseTicketPrice;
        return false;
    }

    private decimal CurrentBasePrice()
    {
        if (TryParseBasePrice(out decimal parsed))
        {
            return parsed;
        }

        return IsEditMode && SelectedShowtime is not null
            ? SelectedShowtime.BaseTicketPrice
            : ShowtimeData.StandardBaseTicketPrice;
    }

    private static DateOnly GetMonday(DateTime date)
    {
        int diff = ((int)date.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        return DateOnly.FromDateTime(date.Date.AddDays(-diff));
    }

    private void RebuildWeeklyGrid()
    {
        DateOnly weekEnd = WeekStartDate.AddDays(6);
        WeekRangeLabel = $"{WeekStartDate:dd/MM/yyyy} – {weekEnd:dd/MM/yyyy}";

        WeeklyDayHeaders.Clear();
        string[] dayNames = ["T2", "T3", "T4", "T5", "T6", "T7", "CN"];
        DateOnly today = DateOnly.FromDateTime(DateTime.Today);
        for (int i = 0; i < 7; i++)
        {
            DateOnly d = WeekStartDate.AddDays(i);
            WeeklyDayHeaders.Add(new WeeklyDayHeader(d, dayNames[i], d.ToString("dd/MM", CultureInfo.InvariantCulture), d == today));
        }

        WeeklyRoomRows.Clear();
        foreach (ShowtimeRoomOption room in RoomOptions)
        {
            var cells = new List<WeeklyRoomDayCell>(7);
            for (int i = 0; i < 7; i++)
            {
                DateOnly d = WeekStartDate.AddDays(i);
                string dateSql = d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                List<WeeklyShowtimeChip> chips = _allShowtimes
                    .Where(s => s.RoomId == room.RoomId && s.ShowDateSql == dateSql)
                    .OrderBy(s => s.StartTimeSql, StringComparer.Ordinal)
                    .Select(s => new WeeklyShowtimeChip(
                        s.ShowtimeId,
                        s.TimeRangeDisplay.Split('-')[0].Trim(),
                        s.MovieTitle,
                        s.Format,
                        s.Status,
                        s.OccupancyDisplay,
                        s.Status is nameof(ShowtimeStatus.OpenForSale) or nameof(ShowtimeStatus.Scheduled)))
                    .ToList();
                cells.Add(new WeeklyRoomDayCell(room.RoomId, d, chips));
            }

            WeeklyRoomRows.Add(new WeeklyRoomRow(room.RoomId, room.Name, room.RoomTypeDisplay, cells));
        }
    }

    private ShowtimeMovieOption? FirstSchedulableMovie()
        => MovieOptions.FirstOrDefault(m => m.Status != nameof(MovieStatus.Ended)) ?? MovieOptions.FirstOrDefault();

    private ShowtimeRoomOption? FirstActiveRoom()
        => RoomOptions.FirstOrDefault(r => r.IsActive) ?? RoomOptions.FirstOrDefault();

    private void NotifyModeChanged()
    {
        OnPropertyChanged(nameof(IsEditMode));
        OnPropertyChanged(nameof(SelectedHasActiveTickets));
        OnPropertyChanged(nameof(CanEditScheduleCore));
        OnPropertyChanged(nameof(FormHeaderText));
        OnPropertyChanged(nameof(FormModeBadge));
        OnPropertyChanged(nameof(ActiveTicketsNoticeText));
        OnPropertyChanged(nameof(StandardBasePriceDisplay));
    }
}
