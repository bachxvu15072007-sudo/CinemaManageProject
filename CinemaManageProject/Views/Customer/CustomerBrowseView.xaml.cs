using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.ViewModels;
using CinemaManageProject.ViewModels.Customer;

namespace CinemaManageProject.Views.Customer;

public partial class CustomerBrowseView : UserControl
{
    private const double StripScrollStep = 340d;

    public CustomerBrowseView()
    {
        InitializeComponent();
    }

    private CustomerBrowseViewModel? ViewModel => DataContext as CustomerBrowseViewModel;

    private void OnFilterNowShowingClick(object sender, RoutedEventArgs e)
    {
        ViewModel?.SetStatusFilter(nameof(MovieStatus.NowShowing));
        PosterStripScrollViewer.ScrollToHorizontalOffset(0);
    }

    private void OnFilterComingSoonClick(object sender, RoutedEventArgs e)
    {
        ViewModel?.SetStatusFilter(nameof(MovieStatus.ComingSoon));
        PosterStripScrollViewer.ScrollToHorizontalOffset(0);
    }

    private void OnFilterAllClick(object sender, RoutedEventArgs e)
    {
        ViewModel?.SetStatusFilter("All");
        PosterStripScrollViewer.ScrollToHorizontalOffset(0);
    }

    private void OnSelectMovieClick(object sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: BrowseMovieCardItem movie })
        {
            ViewModel?.SelectMovie(movie);
        }
    }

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

    private void OnClearSeatsClick(object sender, RoutedEventArgs e) => ViewModel?.ClearSelectedSeats();
    private void OnApplyMaxPointsClick(object sender, RoutedEventArgs e) => ViewModel?.ApplyMaxPoints();
    private void OnConfirmBookingClick(object sender, RoutedEventArgs e) => ViewModel?.ConfirmBooking();

    private void OnPrintLastBookingClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.LastBookingReceiptData is not PrintableReceiptData receipt)
        {
            return;
        }

        var doc = TicketPrintHelper.BuildPosReceiptAndTicketsDocument(receipt);
        PrintPreviewWindow.ShowPreview(
            Window.GetWindow(this),
            doc,
            $"Vé điện tử QR — {receipt.OrderCode}",
            $"{receipt.Tickets.Count} vé • {receipt.CustomerDisplay}",
            $"Cineverse_Ticket_{receipt.OrderCode}");
    }
}
