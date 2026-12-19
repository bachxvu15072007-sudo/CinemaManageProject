using System.Globalization;
using CinemaManageProject.Models;

namespace CinemaManageProject.Helpers;

/// <summary>
/// Các hàm định dạng chuỗi hiển thị dùng chung (tiền tệ VNĐ, ngày giờ, phương thức thanh toán, trạng thái).
/// </summary>
public static class FormatHelper
{
    private static readonly CultureInfo ViCulture = CultureInfo.GetCultureInfo("vi-VN");

    /// <summary>
    /// Định dạng số tiền sang chuẩn VNĐ (ví dụ: 120.000đ).
    /// </summary>
    public static string FormatVnd(decimal amount) => $"{amount.ToString("N0", ViCulture)}đ";

    /// <summary>
    /// Định dạng điểm thưởng hội viên theo chuẩn phân tách hàng nghìn tiếng Việt.
    /// </summary>
    public static string FormatPoints(int points) => $"{points.ToString("N0", ViCulture)} điểm";

    /// <summary>
    /// Dịch hạng thành viên sang nhãn hiển thị đầy đủ kèm tên tiếng Anh.
    /// </summary>
    public static string FormatTier(string? tier) => tier switch
    {
        nameof(CustomerTier.Silver) => "Hạng Bạc (Silver)",
        nameof(CustomerTier.Gold) => "Hạng Vàng (Gold)",
        nameof(CustomerTier.Platinum) => "Bạch kim (Platinum)",
        _ => "Thành viên (Member)"
    };

    /// <summary>
    /// Chuyển chuỗi ngày giờ lưu trong SQLite sang định dạng dễ đọc.
    /// </summary>
    public static string FormatSqlDateTime(string raw, string format = "dd/MM HH:mm")
        => DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out DateTime dt)
            ? dt.ToString(format, CultureInfo.InvariantCulture)
            : raw;

    /// <summary>
    /// Dịch kênh đặt vé từ mã lưu trong DB sang nhãn tiếng Việt thống nhất.
    /// </summary>
    public static string FormatBookingChannel(string raw) => raw == nameof(BookingChannel.SelfService)
        ? "Tự đặt"
        : "Tại quầy";

    /// <summary>
    /// Dịch phương thức thanh toán từ mã lưu trong DB sang tiếng Việt.
    /// </summary>
    public static string FormatPaymentMethod(string raw) => raw switch
    {
        nameof(PaymentMethod.Cash) => "Tiền mặt",
        nameof(PaymentMethod.BankTransfer) => "Chuyển khoản",
        nameof(PaymentMethod.Card) => "Thẻ",
        nameof(PaymentMethod.EWallet) => "Ví điện tử",
        _ => raw
    };

    /// <summary>
    /// Dịch trạng thái phim, suất chiếu, hóa đơn và vé sang tiếng Việt.
    /// </summary>
    public static string FormatStatusLabel(string raw) => raw switch
    {
        nameof(MovieStatus.ComingSoon) => "Sắp chiếu",
        nameof(MovieStatus.NowShowing) => "Đang chiếu",
        nameof(MovieStatus.Ended) => "Ngừng chiếu",
        nameof(ShowtimeStatus.OpenForSale) => "Đang mở bán",
        nameof(ShowtimeStatus.Scheduled) => "Đã lên lịch",
        nameof(ShowtimeStatus.Completed) => "Đã chiếu",
        nameof(OrderStatus.Paid) => "Đã thanh toán",
        nameof(OrderStatus.PartiallyRefunded) => "Hoàn một phần",
        nameof(TicketStatus.Booked) => "Chờ soát vé",
        nameof(TicketStatus.CheckedIn) => "Đã check-in",
        nameof(OrderStatus.Cancelled) => "Đã hủy",
        _ => raw
    };

    /// <summary>
    /// Dịch loại phòng chiếu từ mã lưu trong DB sang nhãn dễ đọc.
    /// </summary>
    public static string FormatRoomType(string raw) => raw switch
    {
        nameof(RoomType.Standard2D) => "2D Tiêu chuẩn",
        nameof(RoomType.Standard3D) => "3D",
        nameof(RoomType.IMAX) => "IMAX",
        nameof(RoomType.VIP) => "VIP",
        _ => raw
    };

    /// <summary>
    /// Dịch loại ghế ngồi sang nhãn tiếng Việt.
    /// </summary>
    public static string FormatSeatType(string raw) => raw switch
    {
        nameof(SeatType.Standard) => "Ghế Thường",
        nameof(SeatType.VIP) => "Ghế VIP",
        nameof(SeatType.Couple) => "Ghế Đôi",
        _ => raw
    };
}
