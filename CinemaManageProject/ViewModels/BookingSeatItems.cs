using System.Collections.ObjectModel;
using System.Globalization;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace CinemaManageProject.ViewModels;

/// <summary>
/// Nhóm ghế theo từng hàng dùng chung cho sơ đồ chọn ghế (Staff POS và Customer Self-Booking).
/// </summary>
public sealed class BookingSeatRowGroup
{
    public BookingSeatRowGroup(string rowLabel, IEnumerable<BookingSeatCellItem> seats)
    {
        RowLabel = rowLabel;
        Seats = new ObservableCollection<BookingSeatCellItem>(seats);
    }

    public string RowLabel { get; }
    public ObservableCollection<BookingSeatCellItem> Seats { get; }
}

/// <summary>
/// Ô ghế tương tác trên sơ đồ chọn ghế với trạng thái Thường / VIP / Đôi / Đang chọn / Đã đặt / Bảo trì.
/// </summary>
public sealed partial class BookingSeatCellItem : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisualState))]
    private bool _isSelected;

    public BookingSeatCellItem(ShowtimeSeatRow row, decimal unitPrice)
    {
        SeatId = row.SeatId;
        RoomId = row.RoomId;
        RowLabel = row.RowLabel;
        SeatNumber = row.SeatNumber;
        SeatCode = row.SeatCode;
        SeatType = row.SeatType;
        PriceMultiplier = row.PriceMultiplier;
        IsActive = row.IsActive;
        IsBooked = row.IsBooked;
        UnitPrice = unitPrice;
    }

    public int SeatId { get; }
    public int RoomId { get; }
    public string RowLabel { get; }
    public int SeatNumber { get; }
    public string SeatCode { get; }
    public string SeatType { get; }
    public decimal PriceMultiplier { get; }
    public bool IsActive { get; }
    public bool IsBooked { get; }
    public decimal UnitPrice { get; }

    public bool IsCouple => SeatType == nameof(Models.SeatType.Couple);

    public string VisualState => !IsActive
        ? "Maintenance"
        : IsBooked
            ? "Booked"
            : IsSelected
                ? "Selected"
                : SeatType;

    public string SeatTypeDisplay => FormatHelper.FormatSeatType(SeatType);
    public string UnitPriceText => FormatHelper.FormatVnd(UnitPrice);

    public string ToolTipText => !IsActive
        ? $"{SeatCode} • Bảo trì (Không thể đặt)"
        : IsBooked
            ? $"{SeatCode} • Đã có khách đặt"
            : $"{SeatCode} • {SeatTypeDisplay} • {UnitPriceText}";
}

/// <summary>
/// Các hàm phụ trợ nạp sơ đồ ghế và chọn/bỏ chọn ghế dùng chung cho Staff POS và Customer Self-Booking.
/// </summary>
public static class BookingSeatSelectionHelper
{
    public static void LoadSeatRows(OpenShowtimeOption showtime, ICollection<BookingSeatRowGroup> seatRows)
    {
        seatRows.Clear();

        List<ShowtimeSeatRow> rows = BookingData.LoadShowtimeSeatMap(showtime.ShowtimeId);
        foreach (IGrouping<int, ShowtimeSeatRow> group in rows.GroupBy(r => r.RowIndex).OrderBy(g => g.Key))
        {
            string label = group.First().RowLabel;
            IEnumerable<BookingSeatCellItem> cells = group.Select(r => new BookingSeatCellItem(
                r,
                BookingData.CalculateSeatUnitPrice(showtime.BaseTicketPrice, showtime.RoomSurcharge, r.PriceMultiplier)));
            seatRows.Add(new BookingSeatRowGroup(label, cells));
        }
    }

    public static bool ToggleSeat(
        BookingSeatCellItem? seat,
        ICollection<BookingSeatCellItem> selectedSeats,
        string maintenanceSuffix,
        string bookedSuffix,
        string maxLimitMessage,
        out string? errorMessage)
    {
        errorMessage = null;
        if (seat is null)
        {
            return false;
        }

        if (!seat.IsActive)
        {
            errorMessage = $"Ghế {seat.SeatCode} đang bảo trì, {maintenanceSuffix}.";
            return false;
        }

        if (seat.IsBooked)
        {
            errorMessage = $"Ghế {seat.SeatCode} {bookedSuffix} ở suất chiếu này.";
            return false;
        }

        if (seat.IsSelected)
        {
            seat.IsSelected = false;
            selectedSeats.Remove(seat);
            return true;
        }

        if (selectedSeats.Count >= BookingData.MaxSeatsPerOrder)
        {
            errorMessage = maxLimitMessage;
            return false;
        }

        seat.IsSelected = true;
        selectedSeats.Add(seat);
        return true;
    }

    public static void ClearSelectedSeats(ICollection<BookingSeatCellItem> selectedSeats)
    {
        foreach (BookingSeatCellItem seat in selectedSeats)
        {
            seat.IsSelected = false;
        }

        selectedSeats.Clear();
    }

    public static int ParseValidPoints(string? raw, int maxRedeemablePoints)
    {
        if (maxRedeemablePoints <= 0)
        {
            return 0;
        }

        if (!int.TryParse((raw ?? string.Empty).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int pts) || pts < 0)
        {
            return 0;
        }

        return Math.Min(pts, maxRedeemablePoints);
    }

    public static string FormatSelectedSeats(IReadOnlyCollection<BookingSeatCellItem> selectedSeats)
        => selectedSeats.Count == 0
            ? "Chưa chọn ghế nào"
            : string.Join(", ", selectedSeats.Select(s => $"{s.SeatCode} ({s.UnitPriceText})"));

    public static string FormatDiscount(decimal discountAmount, int pointsUsed)
        => discountAmount > 0m
            ? $"-{FormatHelper.FormatVnd(discountAmount)} ({pointsUsed} điểm)"
            : "0đ";
}
