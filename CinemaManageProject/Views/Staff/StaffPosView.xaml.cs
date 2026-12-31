using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CinemaManageProject.Helpers;
using CinemaManageProject.ViewModels;
using CinemaManageProject.ViewModels.Staff;

namespace CinemaManageProject.Views.Staff;

public partial class StaffPosView : UserControl
{
    private const double StripScrollStep = 340d;

    public StaffPosView()
    {
        InitializeComponent();
    }

    private StaffPosViewModel? ViewModel => DataContext as StaffPosViewModel;

    private void OnSelectMovieClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: PosMoviePosterItem movie })
        {
            ViewModel?.SelectMovie(movie);
        }
    }

    private void OnShowAllMoviesClick(object sender, RoutedEventArgs e)
        => ViewModel?.ShowAllMovies();

    private void OnScrollLeftClick(object sender, RoutedEventArgs e) => PosterHelper.ScrollStripBy(PosterStripScrollViewer, -StripScrollStep);
    private void OnScrollRightClick(object sender, RoutedEventArgs e) => PosterHelper.ScrollStripBy(PosterStripScrollViewer, StripScrollStep);
    private void OnPosterStripScrollChanged(object sender, ScrollChangedEventArgs e) => PosterHelper.UpdateStripScrollButtons(PosterStripScrollViewer, ScrollLeftButton, ScrollRightButton);
    private void OnPosterStripPreviewMouseWheel(object sender, MouseWheelEventArgs e) => PosterHelper.HandleStripPreviewMouseWheel(PosterStripScrollViewer, sender, e);

    private void OnSeatClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: BookingSeatCellItem seat })
        {
            ViewModel?.ToggleSeat(seat);
        }
    }

    private void OnClearSeatsClick(object sender, RoutedEventArgs e)
        => ViewModel?.ClearSelectedSeats();

    private void OnLookupCustomerClick(object sender, RoutedEventArgs e)
        => ViewModel?.LookupCustomer();

    private void OnCustomerPhoneKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ViewModel?.LookupCustomer();
        }
    }

    private void OnClearCustomerClick(object sender, RoutedEventArgs e)
        => ViewModel?.ClearCustomer();

    private void OnApplyMaxPointsClick(object sender, RoutedEventArgs e)
        => ViewModel?.ApplyMaxPoints();

    private void OnExactCashClick(object sender, RoutedEventArgs e)
        => ViewModel?.SetExactCash();

    private void OnQuickCashClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string raw } &&
            decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal amount))
        {
            ViewModel?.SetQuickCash(amount);
        }
    }

    private void OnCompleteSaleClick(object sender, RoutedEventArgs e)
        => ViewModel?.CompleteSale();

    private void OnPrintLastReceiptClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.LastReceiptData is not { } receipt)
        {
            return;
        }

        var doc = TicketPrintHelper.BuildPosReceiptAndTicketsDocument(receipt);
        PrintPreviewWindow.ShowPreview(
            Window.GetWindow(this),
            doc,
            $"Hóa đơn & Cuống vé {receipt.OrderCode}",
            $"{receipt.Tickets.Count} vé kèm mã QR check-in · {receipt.CustomerDisplay}",
            $"HoaDon_{receipt.OrderCode}");
    }
}
