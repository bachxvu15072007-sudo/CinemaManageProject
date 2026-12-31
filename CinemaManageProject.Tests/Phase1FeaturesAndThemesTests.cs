using System.IO;
using System.Windows.Documents;
using System.Windows.Media;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.ViewModels;
using CinemaManageProject.ViewModels.Admin;
using CinemaManageProject.ViewModels.Customer;
using CinemaManageProject.ViewModels.Staff;
using ClosedXML.Excel;
using Xunit;

namespace CinemaManageProject.Tests;

[Collection("CinemaDatabase")]
public sealed class Phase1FeaturesAndThemesTests
{
    private readonly CinemaDatabaseFixture _db;

    public Phase1FeaturesAndThemesTests(CinemaDatabaseFixture db)
    {
        _db = db;
        _db.ResetDatabase();
    }

    [Fact]
    public void ChartGeometryHelper_DailyBarsAndDonutSlices_HandleEmptySingleAndMultiSliceData()
    {
        // 1. Tập rỗng
        List<DailyRevenueChartItem> emptyBars = ChartGeometryHelper.BuildDailyRevenueBars([], out decimal emptyMax, out int emptyDays);
        Assert.Empty(emptyBars);
        Assert.Equal(0m, emptyMax);
        Assert.Equal(0, emptyDays);

        // 2. Nhiều ngày (> 14 ngày phải giữ đúng 14 ngày gần nhất và đánh dấu ngày cao nhất)
        DateOnly start = new(2026, 11, 1);
        List<(DateOnly Date, decimal Amount)> samples = [];
        for (int i = 0; i < 16; i++)
        {
            samples.Add((start.AddDays(i), i == 10 ? 500_000m : 100_000m + (i * 10_000m)));
        }

        List<DailyRevenueChartItem> bars = ChartGeometryHelper.BuildDailyRevenueBars(samples, out decimal maxRev, out int totalDays);
        Assert.Equal(16, totalDays);
        Assert.Equal(ChartGeometryHelper.MaxVisibleDailyBars, bars.Count);
        Assert.Equal(500_000m, maxRev);
        Assert.Single(bars, b => b.IsPeak);
        Assert.Equal(start.AddDays(10), bars.Single(b => b.IsPeak).Date);
        Assert.All(bars, b => Assert.InRange(b.BarHeight, 8d, ChartGeometryHelper.BarChartMaxHeight));

        // 3. Donut 100% đơn phương thức phải tạo Geometry đóng băng hợp lệ (không rỗng)
        List<DonutChartSliceItem> singleSlice = ChartGeometryHelper.BuildPaymentDonutSlices(
        [
            (nameof(PaymentMethod.Cash), "Tiền mặt", 3, 300_000m, "100%", 1.0),
            (nameof(PaymentMethod.Card), "Thẻ", 0, 0m, "0%", 0.0)
        ]);
        Assert.NotNull(singleSlice[0].ArcGeometry);
        Assert.True(singleSlice[0].ArcGeometry!.IsFrozen);
        Assert.False(singleSlice[0].ArcGeometry!.Bounds.IsEmpty);
        Assert.Null(singleSlice[1].ArcGeometry);

        // 4. Donut đa phương thức
        List<DonutChartSliceItem> multiSlices = ChartGeometryHelper.BuildPaymentDonutSlices(
        [
            (nameof(PaymentMethod.Cash), "Tiền mặt", 2, 200_000m, "50%", 0.5),
            (nameof(PaymentMethod.EWallet), "Ví điện tử", 2, 200_000m, "50%", 0.5)
        ]);
        Assert.All(multiSlices, s =>
        {
            Assert.NotNull(s.ArcGeometry);
            Assert.True(s.ArcGeometry!.IsFrozen);
        });
    }

    [Fact]
    public void AdminOrdersViewModel_ChartsAndReportSnapshot_MatchFilteredDataAndReactToFilters()
    {
        var vm = new AdminOrdersViewModel();
        RevenueReportSnapshot fullSnap = vm.BuildRevenueReportSnapshot();

        Assert.False(vm.HasNoDailyRevenueChart);
        Assert.False(vm.HasNoPaymentDonut);
        Assert.Equal(fullSnap.FilteredRevenue, vm.PaymentDonutSlices.Sum(s => s.RevenueAmount));
        Assert.Equal(fullSnap.FilteredRevenue, vm.DailyRevenueBars.Sum(b => b.RevenueAmount));
        Assert.Equal(FormatHelper.FormatVnd(fullSnap.FilteredRevenue), vm.FilteredRevenueText);

        // Lọc chỉ các đơn đã hủy -> cả 2 biểu đồ tự chuyển sang trạng thái rỗng
        vm.SelectedStatusFilterOption = vm.StatusFilterOptions.Single(o => o.Value == nameof(OrderStatus.Cancelled));
        Assert.True(vm.HasNoDailyRevenueChart);
        Assert.True(vm.HasNoPaymentDonut);
        Assert.Equal("0đ", vm.FilteredRevenueText);

        // Đặt lại bộ lọc -> biểu đồ khôi phục và hóa đơn đang chọn tạo được phiếu in hợp lệ
        vm.ResetFilters();
        Assert.False(vm.HasNoDailyRevenueChart);
        PrintableReceiptData? selectedReceipt = vm.BuildSelectedOrderReceipt();
        Assert.NotNull(selectedReceipt);
        Assert.Equal(vm.SelectedOrder!.OrderCode, selectedReceipt!.OrderCode);
        Assert.NotEmpty(selectedReceipt.Tickets);
    }

    [Fact]
    public void ExcelReportHelper_ExportRevenueReport_CreatesValid3SheetWorkbookMatchingSnapshot()
    {
        var vm = new AdminOrdersViewModel();
        RevenueReportSnapshot snap = vm.BuildRevenueReportSnapshot();
        string tempPath = Path.Combine(Path.GetTempPath(), $"cineverse_report_{Guid.NewGuid():N}.xlsx");

        try
        {
            ExcelReportHelper.ExportRevenueReport(tempPath, snap);
            Assert.True(File.Exists(tempPath));
            Assert.True(new FileInfo(tempPath).Length > 0);

            using var wb = new XLWorkbook(tempPath);
            Assert.Equal(3, wb.Worksheets.Count);
            Assert.Equal("Tong quan", wb.Worksheet(1).Name);
            Assert.Equal("Doanh thu theo phim", wb.Worksheet(2).Name);
            Assert.Equal("Danh sach hoa don", wb.Worksheet(3).Name);

            // Kiểm tra số liệu tổng hợp ở Sheet 1 khớp FilteredRevenue
            IXLWorksheet overview = wb.Worksheet("Tong quan");
            Assert.Equal((double)snap.FilteredRevenue, overview.Cell(7, 2).GetDouble(), precision: 2);

            // Kiểm tra số dòng phim ở Sheet 2 & số dòng hóa đơn ở Sheet 3
            IXLWorksheet moviesWs = wb.Worksheet("Doanh thu theo phim");
            Assert.Equal(snap.MovieRevenues[0].MovieTitle, moviesWs.Cell(6, 2).GetString());

            IXLWorksheet ordersWs = wb.Worksheet("Danh sach hoa don");
            Assert.Equal(snap.Orders[0].OrderCode, ordersWs.Cell(6, 1).GetString());
            int totalRowIndex = 6 + snap.Orders.Count;
            Assert.Equal((double)snap.FilteredRevenue, ordersWs.Cell(totalRowIndex, 11).GetDouble(), precision: 2);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    [Fact]
    public void QrCodeAndTicketPrintHelper_GenerateValidPngAndFlowDocuments()
    {
        byte[] png = QrCodeHelper.GenerateQrPngBytes("VE-KHACH101", pixelsPerModule: 6);
        Assert.True(png.Length > 100);
        // Chữ ký tệp PNG chuẩn: 89 50 4E 47
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4).ToArray());
        Assert.Throws<ArgumentException>(() => QrCodeHelper.GenerateQrPngBytes("   "));

        RunOnStaThread(() =>
        {
            ImageSource? qrImg = QrCodeHelper.TryCreateQrImage("VE-KHACH101", pixelsPerModule: 6);
            Assert.NotNull(qrImg);
            Assert.True(qrImg!.IsFrozen);

            // Kiểm tra tạo 3 loại FlowDocument (Cuống vé, Hóa đơn POS + vé, Báo cáo doanh thu)
            var ordersVm = new AdminOrdersViewModel();
            RevenueReportSnapshot reportSnap = ordersVm.BuildRevenueReportSnapshot();
            PrintableReceiptData receipt = ordersVm.BuildSelectedOrderReceipt()!;

            FlowDocument singleTicketDoc = TicketPrintHelper.BuildSingleTicketDocument(receipt.Tickets[0]);
            FlowDocument receiptDoc = TicketPrintHelper.BuildPosReceiptAndTicketsDocument(receipt);
            FlowDocument revenueDoc = TicketPrintHelper.BuildRevenueSummaryDocument(reportSnap);

            Assert.NotEmpty(singleTicketDoc.Blocks);
            Assert.NotEmpty(receiptDoc.Blocks);
            Assert.NotEmpty(revenueDoc.Blocks);

            // Kiểm tra CustomerMyTicketsViewModel tự sinh ảnh QR cho vé đang chọn
            User? prevUser = App.CurrentUser;
            try
            {
                App.CurrentUser = AuthData.Authenticate("khach1", "Khach@123").User;
                var myTicketsVm = new CustomerMyTicketsViewModel();
                Assert.NotNull(myTicketsVm.SelectedTicket);
                Assert.NotNull(myTicketsVm.SelectedTicketQrImage);
                Assert.True(myTicketsVm.HasSelectedTicketQr);
                Assert.NotNull(myTicketsVm.BuildSelectedTicketPrintData());

                // Kiểm tra StaffPosViewModel sau khi xuất vé lưu sẵn LastReceiptData để in
                App.CurrentUser = AuthData.Authenticate("staff1", "Staff@123").User;
                var posVm = new StaffPosViewModel();
                posVm.SelectedShowtime = posVm.Showtimes.First(s => s.ShowtimeId == 7);
                BookingSeatCellItem seat = posVm.SeatRows.SelectMany(r => r.Seats).First(s => s.IsActive && !s.IsBooked);
                posVm.ToggleSeat(seat);
                posVm.SetExactCash();
                posVm.CompleteSale();

                Assert.True(posVm.CanPrintLastReceipt);
                Assert.NotNull(posVm.LastReceiptData);
                Assert.Single(posVm.LastReceiptData!.Tickets);
            }
            finally
            {
                App.CurrentUser = prevUser;
            }
        });
    }

    [Fact]
    public void ThemeHelper_FourSeasonsAndOriginalTheme5_SwitchCleanlyWithFrozenBrushes()
    {
        Assert.Equal(5, ThemeHelper.ThemeOptions.Count);
        Assert.Equal(CinemaThemeId.Spring, ThemeHelper.ThemeOptions[0].Id);
        Assert.Equal(CinemaThemeId.Summer, ThemeHelper.ThemeOptions[1].Id);
        Assert.Equal(CinemaThemeId.Autumn, ThemeHelper.ThemeOptions[2].Id);
        Assert.Equal(CinemaThemeId.Winter, ThemeHelper.ThemeOptions[3].Id);
        Assert.Equal(CinemaThemeId.Original, ThemeHelper.ThemeOptions[4].Id);

        CinemaThemeId previous = ThemeHelper.Palette.CurrentThemeId;
        try
        {
            HashSet<string> accents = [];
            foreach (CinemaThemeOption option in ThemeHelper.ThemeOptions)
            {
                ThemeHelper.ApplyTheme(option.Id, savePreference: false);
                Assert.Equal(option.Id, ThemeHelper.Palette.CurrentThemeId);
                Assert.True(ThemeHelper.Palette.BgDeepBrush.IsFrozen);
                Assert.True(ThemeHelper.Palette.BgBaseBrush.IsFrozen);
                Assert.True(ThemeHelper.Palette.BgCardBrush.IsFrozen);
                Assert.True(ThemeHelper.Palette.AccentBrush.IsFrozen);
                Assert.True(ThemeHelper.Palette.AmbientWashBrush.IsFrozen);
                accents.Add(ThemeHelper.Palette.AccentHex);
            }

            // Cả 5 chủ đề đều có màu nhấn riêng biệt
            Assert.Equal(5, accents.Count);

            // Chủ đề #5 (Nguyên bản) giữ đúng 100% Warm Charcoal & Marquee Amber gốc
            ThemeHelper.ApplyTheme(CinemaThemeId.Original, savePreference: false);
            Assert.Equal("#E5A93C", ThemeHelper.Palette.AccentHex);
            Assert.Equal(Brushes.Transparent, ThemeHelper.Palette.AmbientWashBrush);
        }
        finally
        {
            ThemeHelper.ApplyTheme(previous, savePreference: false);
        }
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (captured is not null)
        {
            throw captured;
        }
    }
}
