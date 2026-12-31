using System.Windows;
using System.Windows.Documents;
using CinemaManageProject.Helpers;

namespace CinemaManageProject.Views;

/// <summary>
/// Cửa sổ xem trước bản in cuống vé (QR), phiếu hóa đơn POS và báo cáo doanh thu trước khi in hoặc xuất PDF.
/// </summary>
public partial class PrintPreviewWindow : Window
{
    private readonly FlowDocument _document;
    private readonly string _jobTitle;

    public PrintPreviewWindow(FlowDocument document, string title, string subtitle, string jobTitle)
    {
        InitializeComponent();
        App.ApplyDarkTitleBar(this);

        _document = document;
        _jobTitle = jobTitle;

        Title = $"{title} — CINEVERSE CINEMA";
        PreviewTitleText.Text = title;
        PreviewSubtitleText.Text = subtitle;
        DocumentViewer.Document = _document;
    }

    public static void ShowPreview(Window? owner, FlowDocument document, string title, string subtitle, string jobTitle)
    {
        var window = new PrintPreviewWindow(document, title, subtitle, jobTitle);
        if (owner is not null && owner != window)
        {
            window.Owner = owner;
        }

        window.ShowDialog();
    }

    private void OnPrintClick(object sender, RoutedEventArgs e)
    {
        HideBanners();
        if (TicketPrintHelper.PrintWithDialog(_document, _jobTitle, out string? msg))
        {
            ShowSuccess(msg ?? "Đã gửi lệnh in thành công.");
        }
        else if (!string.IsNullOrWhiteSpace(msg))
        {
            ShowError(msg);
        }
    }

    private void OnExportPdfClick(object sender, RoutedEventArgs e)
    {
        HideBanners();
        if (TicketPrintHelper.ExportPdfWithMicrosoftPrinter(_document, _jobTitle, out string? msg))
        {
            ShowSuccess(msg ?? "Đã xuất PDF thành công.");
        }
        else if (!string.IsNullOrWhiteSpace(msg))
        {
            ShowError(msg);
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void HideBanners()
    {
        ErrorBanner.Visibility = Visibility.Collapsed;
        SuccessBanner.Visibility = Visibility.Collapsed;
    }

    private void ShowError(string message)
    {
        ErrorBannerText.Text = message;
        ErrorBanner.Visibility = Visibility.Visible;
    }

    private void ShowSuccess(string message)
    {
        SuccessBannerText.Text = message;
        SuccessBanner.Visibility = Visibility.Visible;
    }
}
