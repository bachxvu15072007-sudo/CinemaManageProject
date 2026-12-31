using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using CinemaManageProject.Helpers;
using CinemaManageProject.ViewModels.Admin;
using Microsoft.Win32;

namespace CinemaManageProject.Views.Admin;

/// <summary>
/// Màn hình tra cứu Hóa đơn &amp; Doanh thu dành cho Admin (biểu đồ, xuất Excel 3 sheet, xem trước &amp; in PDF).
/// </summary>
public partial class AdminOrdersView : UserControl
{
    public AdminOrdersView()
    {
        InitializeComponent();
    }

    private AdminOrdersViewModel? ViewModel => DataContext as AdminOrdersViewModel;

    private void OnResetFiltersClick(object sender, RoutedEventArgs e)
        => ViewModel?.ResetFilters();

    private void OnExportExcelClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        ViewModel.SetFeedbackMessage();

        var dialog = new SaveFileDialog
        {
            Title = "Xuất báo cáo doanh thu ra Excel",
            Filter = "Excel Workbook (*.xlsx)|*.xlsx",
            DefaultExt = ".xlsx",
            FileName = $"BaoCaoDoanhThu_{DateTime.Now.ToString("yyyyMMdd_HHmm", CultureInfo.InvariantCulture)}.xlsx"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            RevenueReportSnapshot snapshot = ViewModel.BuildRevenueReportSnapshot();
            ExcelReportHelper.ExportRevenueReport(dialog.FileName, snapshot);
            ViewModel.SetFeedbackMessage(successMessage: $"Đã xuất báo cáo Excel 3 sheet tới: {dialog.FileName}");

            MessageBoxResult openNow = MessageBox.Show(
                $"Đã xuất báo cáo Excel thành công tại:\n{dialog.FileName}\n\nBạn có muốn mở tệp ngay bây giờ không?",
                "Xuất Excel thành công",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (openNow == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo(dialog.FileName) { UseShellExecute = true });
            }
        }
        catch (IOException ex)
        {
            ViewModel.SetFeedbackMessage(errorMessage: $"Không thể ghi tệp Excel (có thể tệp đang mở trong Excel): {ex.Message}");
        }
        catch (Exception ex)
        {
            ViewModel.SetFeedbackMessage(errorMessage: $"Xuất báo cáo Excel thất bại: {ex.Message}");
        }
    }

    private void OnPrintReportClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        ViewModel.SetFeedbackMessage();
        RevenueReportSnapshot snapshot = ViewModel.BuildRevenueReportSnapshot();
        var doc = TicketPrintHelper.BuildRevenueSummaryDocument(snapshot);
        PrintPreviewWindow.ShowPreview(
            Window.GetWindow(this),
            doc,
            "Xem trước Báo cáo Doanh thu",
            snapshot.FilterSummary,
            $"BaoCaoDoanhThu_{DateTime.Now:yyyyMMdd}");
    }

    private void OnPrintSelectedOrderClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null)
        {
            return;
        }

        PrintableReceiptData? receipt = ViewModel.BuildSelectedOrderReceipt();
        if (receipt is null)
        {
            return;
        }

        var doc = TicketPrintHelper.BuildPosReceiptAndTicketsDocument(receipt);
        PrintPreviewWindow.ShowPreview(
            Window.GetWindow(this),
            doc,
            $"Hóa đơn {receipt.OrderCode}",
            $"{receipt.CustomerDisplay} · {receipt.CreatedAtDisplay}",
            $"HoaDon_{receipt.OrderCode}");
    }
}
