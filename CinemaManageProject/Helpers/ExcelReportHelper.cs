using System.Globalization;
using CinemaManageProject.Data;
using ClosedXML.Excel;

namespace CinemaManageProject.Helpers;

public sealed record RevenueReportPaymentRow(
    string MethodLabel,
    int OrderCount,
    decimal RevenueAmount,
    double ShareRatio);

public sealed record RevenueReportDailyRow(
    string DateDisplay,
    int OrderCount,
    decimal RevenueAmount);

public sealed record RevenueReportMovieRow(
    string MovieTitle,
    int TicketCount,
    decimal RevenueAmount,
    string ShareText);

public sealed record RevenueReportSnapshot(
    DateTime GeneratedAt,
    string FilterSummary,
    decimal FilteredRevenue,
    decimal GlobalRevenue,
    decimal TodayRevenue,
    decimal CounterRevenue,
    int CounterOrdersCount,
    decimal SelfServiceRevenue,
    int SelfServiceOrdersCount,
    int TotalFilteredOrders,
    int EffectiveTicketsCount,
    int CancelledOrdersCount,
    decimal CancelledAmount,
    IReadOnlyList<RevenueReportPaymentRow> PaymentBreakdowns,
    IReadOnlyList<RevenueReportDailyRow> DailyRevenues,
    IReadOnlyList<RevenueReportMovieRow> MovieRevenues,
    IReadOnlyList<AdminOrderSummaryRow> Orders);

/// <summary>
/// Xuất báo cáo doanh thu 3 sheet (.xlsx) bằng ClosedXML (MIT) với định dạng VNĐ, AutoFilter và tiêu đề đồng nhất.
/// </summary>
public static class ExcelReportHelper
{
    private const string VndFormat = "#,##0 \"đ\"";
    private const string PercentFormat = "0.0%";

    private static readonly XLColor DarkHeaderFill = XLColor.FromHtml("#1C1A18");
    private static readonly XLColor SubHeaderFill = XLColor.FromHtml("#262421");
    private static readonly XLColor AccentFill = XLColor.FromHtml("#FFF4DD");
    private static readonly XLColor LightText = XLColor.FromHtml("#EFE9DE");
    private static readonly XLColor AmberText = XLColor.FromHtml("#E5A93C");
    private static readonly XLColor BorderColor = XLColor.FromHtml("#D6D0C4");

    public static void ExportRevenueReport(string filePath, RevenueReportSnapshot data)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(data);

        using var workbook = new XLWorkbook();
        workbook.Properties.Title = "Báo cáo Doanh thu — CINEVERSE CINEMA";
        workbook.Properties.Author = "CINEVERSE CINEMA";

        BuildOverviewSheet(workbook, data);
        BuildMovieRevenueSheet(workbook, data);
        BuildOrdersSheet(workbook, data);

        workbook.SaveAs(filePath);
    }

    private static void BuildOverviewSheet(XLWorkbook workbook, RevenueReportSnapshot data)
    {
        IXLWorksheet ws = workbook.Worksheets.Add("Tong quan");
        ws.Style.Font.FontName = "Segoe UI";
        ws.Style.Font.FontSize = 10;

        StyleBanner(ws, "BÁO CÁO TỔNG QUAN DOANH THU — CINEVERSE CINEMA", data, colSpan: 4);

        // 1. Bảng chỉ số KPI
        int row = 5;
        ws.Cell(row, 1).Value = "1. Chỉ số tổng hợp theo bộ lọc";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 11;
        row++;

        WriteTableHeader(ws, row, ["Chỉ tiêu", "Giá trị", "Ghi chú"]);
        row++;

        (string Label, object Value, string? NumFormat, string Note)[] kpis =
        [
            ("Doanh thu hiệu lực (theo bộ lọc)", data.FilteredRevenue, VndFormat, $"{data.TotalFilteredOrders} hóa đơn • {data.EffectiveTicketsCount} vé hiệu lực"),
            ("Doanh thu toàn rạp / Hôm nay", data.GlobalRevenue, VndFormat, $"Hôm nay: {FormatHelper.FormatVnd(data.TodayRevenue)}"),
            ("Doanh thu kênh tại quầy (POS)", data.CounterRevenue, VndFormat, $"{data.CounterOrdersCount} đơn hiệu lực"),
            ("Doanh thu kênh tự đặt (Online)", data.SelfServiceRevenue, VndFormat, $"{data.SelfServiceOrdersCount} đơn hiệu lực"),
            ("Hóa đơn đã hủy", data.CancelledAmount, VndFormat, $"{data.CancelledOrdersCount} đơn hủy")
        ];

        int kpiStart = row;
        foreach (var kpi in kpis)
        {
            ws.Cell(row, 1).Value = kpi.Label;
            ws.Cell(row, 2).Value = XLCellValue.FromObject(kpi.Value);
            if (!string.IsNullOrEmpty(kpi.NumFormat))
            {
                ws.Cell(row, 2).Style.NumberFormat.Format = kpi.NumFormat;
            }

            ws.Cell(row, 2).Style.Font.Bold = row == kpiStart;
            ws.Cell(row, 3).Value = kpi.Note;
            row++;
        }

        ApplyTableBorders(ws.Range(kpiStart - 1, 1, row - 1, 3));

        // 2. Cơ cấu phương thức thanh toán
        row += 2;
        ws.Cell(row, 1).Value = "2. Cơ cấu phương thức thanh toán";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 11;
        row++;

        int payHeaderRow = row;
        WriteTableHeader(ws, row, ["Phương thức", "Số đơn hiệu lực", "Tỷ trọng", "Doanh thu"]);
        row++;

        foreach (RevenueReportPaymentRow p in data.PaymentBreakdowns)
        {
            ws.Cell(row, 1).Value = p.MethodLabel;
            ws.Cell(row, 2).Value = p.OrderCount;
            ws.Cell(row, 3).Value = p.ShareRatio;
            ws.Cell(row, 3).Style.NumberFormat.Format = PercentFormat;
            ws.Cell(row, 4).Value = p.RevenueAmount;
            ws.Cell(row, 4).Style.NumberFormat.Format = VndFormat;
            row++;
        }

        ApplyTableBorders(ws.Range(payHeaderRow, 1, row - 1, 4));

        // 3. Doanh thu theo ngày
        row += 2;
        ws.Cell(row, 1).Value = "3. Diễn biến doanh thu theo ngày";
        ws.Cell(row, 1).Style.Font.Bold = true;
        ws.Cell(row, 1).Style.Font.FontSize = 11;
        row++;

        int dailyHeaderRow = row;
        WriteTableHeader(ws, row, ["Ngày", "Số đơn hiệu lực", "Doanh thu"]);
        row++;

        if (data.DailyRevenues.Count == 0)
        {
            ws.Cell(row, 1).Value = "Không có đơn hiệu lực trong bộ lọc hiện tại";
            ws.Range(row, 1, row, 3).Merge();
            row++;
        }
        else
        {
            foreach (RevenueReportDailyRow day in data.DailyRevenues)
            {
                ws.Cell(row, 1).Value = day.DateDisplay;
                ws.Cell(row, 2).Value = day.OrderCount;
                ws.Cell(row, 3).Value = day.RevenueAmount;
                ws.Cell(row, 3).Style.NumberFormat.Format = VndFormat;
                row++;
            }
        }

        ApplyTableBorders(ws.Range(dailyHeaderRow, 1, row - 1, 3));
        ws.Columns().AdjustToContents(12, 48);
    }

    private static void BuildMovieRevenueSheet(XLWorkbook workbook, RevenueReportSnapshot data)
    {
        IXLWorksheet ws = workbook.Worksheets.Add("Doanh thu theo phim");
        ws.Style.Font.FontName = "Segoe UI";
        ws.Style.Font.FontSize = 10;

        StyleBanner(ws, "DOANH THU PHÂN BỔ THEO PHIM — CINEVERSE CINEMA", data, colSpan: 5);

        const int headerRow = 5;
        WriteTableHeader(ws, headerRow, ["STT", "Tên phim", "Số vé hiệu lực", "Tỷ trọng", "Doanh thu thực thu"]);

        int row = headerRow + 1;
        int stt = 1;
        foreach (RevenueReportMovieRow m in data.MovieRevenues)
        {
            ws.Cell(row, 1).Value = stt++;
            ws.Cell(row, 2).Value = m.MovieTitle;
            ws.Cell(row, 3).Value = m.TicketCount;
            ws.Cell(row, 4).Value = m.ShareText;
            ws.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
            ws.Cell(row, 5).Value = m.RevenueAmount;
            ws.Cell(row, 5).Style.NumberFormat.Format = VndFormat;
            row++;
        }

        // Dòng tổng cộng
        ws.Cell(row, 1).Value = "TỔNG";
        ws.Range(row, 1, row, 2).Merge();
        ws.Cell(row, 3).Value = data.MovieRevenues.Sum(m => m.TicketCount);
        ws.Cell(row, 4).Value = data.MovieRevenues.Count > 0 ? "100%" : "0%";
        ws.Cell(row, 4).Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        ws.Cell(row, 5).Value = data.MovieRevenues.Sum(m => m.RevenueAmount);
        ws.Cell(row, 5).Style.NumberFormat.Format = VndFormat;

        IXLRange totalRange = ws.Range(row, 1, row, 5);
        totalRange.Style.Font.Bold = true;
        totalRange.Style.Fill.BackgroundColor = AccentFill;

        ApplyTableBorders(ws.Range(headerRow, 1, row, 5));
        if (data.MovieRevenues.Count > 0)
        {
            ws.Range(headerRow, 1, row - 1, 5).SetAutoFilter();
        }

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents(8, 46);
    }

    private static void BuildOrdersSheet(XLWorkbook workbook, RevenueReportSnapshot data)
    {
        IXLWorksheet ws = workbook.Worksheets.Add("Danh sach hoa don");
        ws.Style.Font.FontName = "Segoe UI";
        ws.Style.Font.FontSize = 10;

        StyleBanner(ws, "DANH SÁCH HÓA ĐƠN CHI TIẾT — CINEVERSE CINEMA", data, colSpan: 14);

        const int headerRow = 5;
        string[] headers =
        [
            "Mã hóa đơn",
            "Thời gian tạo",
            "Khách hàng",
            "Số điện thoại",
            "Kênh",
            "Người xử lý",
            "Vé hiệu lực / Tổng",
            "Tạm tính",
            "Điểm đổi",
            "Giảm giá",
            "Thực thu",
            "Thanh toán",
            "Trạng thái",
            "Ghi chú"
        ];
        WriteTableHeader(ws, headerRow, headers);

        int row = headerRow + 1;
        foreach (AdminOrderSummaryRow o in data.Orders)
        {
            ws.Cell(row, 1).Value = o.OrderCode;
            ws.Cell(row, 2).Value = o.CreatedAtDisplay;
            ws.Cell(row, 3).Value = o.CustomerName;
            ws.Cell(row, 4).Value = o.CustomerPhone;
            ws.Cell(row, 5).Value = o.BookingChannelDisplay;
            ws.Cell(row, 6).Value = o.StaffDisplay;
            ws.Cell(row, 7).Value = o.TotalTicketsText;
            ws.Cell(row, 8).Value = o.SubTotalAmount;
            ws.Cell(row, 8).Style.NumberFormat.Format = VndFormat;
            ws.Cell(row, 9).Value = o.PointsUsed;
            ws.Cell(row, 10).Value = o.DiscountAmount;
            ws.Cell(row, 10).Style.NumberFormat.Format = VndFormat;
            ws.Cell(row, 11).Value = o.TotalAmount;
            ws.Cell(row, 11).Style.NumberFormat.Format = VndFormat;
            ws.Cell(row, 12).Value = o.PaymentDisplay;
            ws.Cell(row, 13).Value = o.StatusDisplay;
            ws.Cell(row, 14).Value = o.NoteText;
            row++;
        }

        ws.Cell(row, 1).Value = $"TỔNG ({data.Orders.Count} hóa đơn)";
        ws.Range(row, 1, row, 7).Merge();
        ws.Cell(row, 8).Value = data.Orders.Where(o => o.IsRevenueEffective).Sum(o => o.SubTotalAmount);
        ws.Cell(row, 8).Style.NumberFormat.Format = VndFormat;
        ws.Cell(row, 9).Value = data.Orders.Where(o => o.IsRevenueEffective).Sum(o => o.PointsUsed);
        ws.Cell(row, 10).Value = data.Orders.Where(o => o.IsRevenueEffective).Sum(o => o.DiscountAmount);
        ws.Cell(row, 10).Style.NumberFormat.Format = VndFormat;
        ws.Cell(row, 11).Value = data.FilteredRevenue;
        ws.Cell(row, 11).Style.NumberFormat.Format = VndFormat;

        IXLRange totalRange = ws.Range(row, 1, row, 14);
        totalRange.Style.Font.Bold = true;
        totalRange.Style.Fill.BackgroundColor = AccentFill;

        ApplyTableBorders(ws.Range(headerRow, 1, row, 14));
        if (data.Orders.Count > 0)
        {
            ws.Range(headerRow, 1, row - 1, 14).SetAutoFilter();
        }

        ws.SheetView.FreezeRows(headerRow);
        ws.Columns().AdjustToContents(10, 36);
    }

    private static void StyleBanner(IXLWorksheet ws, string title, RevenueReportSnapshot data, int colSpan)
    {
        IXLRange titleRange = ws.Range(1, 1, 1, colSpan);
        titleRange.Merge();
        titleRange.Value = title;
        titleRange.Style.Font.Bold = true;
        titleRange.Style.Font.FontSize = 14;
        titleRange.Style.Font.FontColor = AmberText;
        titleRange.Style.Fill.BackgroundColor = DarkHeaderFill;
        titleRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(1).Height = 28;

        IXLRange filterRange = ws.Range(2, 1, 2, colSpan);
        filterRange.Merge();
        filterRange.Value = $"Bộ lọc: {data.FilterSummary}";
        filterRange.Style.Font.FontSize = 10;
        filterRange.Style.Font.FontColor = LightText;
        filterRange.Style.Fill.BackgroundColor = SubHeaderFill;
        ws.Row(2).Height = 20;

        IXLRange metaRange = ws.Range(3, 1, 3, colSpan);
        metaRange.Merge();
        metaRange.Value = $"Thời điểm xuất: {data.GeneratedAt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture)}";
        metaRange.Style.Font.Italic = true;
        metaRange.Style.Font.FontSize = 9;
        metaRange.Style.Font.FontColor = XLColor.DimGray;
    }

    private static void WriteTableHeader(IXLWorksheet ws, int row, IReadOnlyList<string> headers)
    {
        for (int col = 0; col < headers.Count; col++)
        {
            IXLCell cell = ws.Cell(row, col + 1);
            cell.Value = headers[col];
            cell.Style.Font.Bold = true;
            cell.Style.Font.FontColor = LightText;
            cell.Style.Fill.BackgroundColor = DarkHeaderFill;
            cell.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }

        ws.Row(row).Height = 22;
    }

    private static void ApplyTableBorders(IXLRange range)
    {
        range.Style.Border.OutsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.InsideBorder = XLBorderStyleValues.Thin;
        range.Style.Border.OutsideBorderColor = BorderColor;
        range.Style.Border.InsideBorderColor = BorderColor;
    }
}
