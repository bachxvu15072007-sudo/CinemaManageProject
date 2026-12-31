using System.Windows;
using System.Windows.Controls;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.ViewModels.Customer;

namespace CinemaManageProject.Views.Customer;

public partial class CustomerMyTicketsView : UserControl
{
    public CustomerMyTicketsView()
    {
        InitializeComponent();
    }

    private CustomerMyTicketsViewModel? ViewModel => DataContext as CustomerMyTicketsViewModel;

    private void OnFilterAllClick(object sender, RoutedEventArgs e) => ViewModel?.SetStatusFilter("All");
    private void OnFilterBookedClick(object sender, RoutedEventArgs e) => ViewModel?.SetStatusFilter(nameof(TicketStatus.Booked));
    private void OnFilterCheckedInClick(object sender, RoutedEventArgs e) => ViewModel?.SetStatusFilter(nameof(TicketStatus.CheckedIn));
    private void OnFilterCancelledClick(object sender, RoutedEventArgs e) => ViewModel?.SetStatusFilter(nameof(TicketStatus.Cancelled));

    private void OnPrintTicketClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.BuildSelectedTicketPrintData() is not { } ticket)
        {
            return;
        }

        var doc = TicketPrintHelper.BuildSingleTicketDocument(ticket);
        PrintPreviewWindow.ShowPreview(
            Window.GetWindow(this),
            doc,
            $"Cuống vé điện tử {ticket.TicketCode}",
            $"{ticket.MovieTitle} · {ticket.RoomName} · Ghế {ticket.SeatCode}",
            $"Ve_{ticket.TicketCode}");
    }

    private void OnCancelTicketClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.SelectedTicket is null)
        {
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(
            $"Bạn có chắc chắn muốn hủy vé {ViewModel.SelectedTicket.TicketCode} ({ViewModel.SelectedTicket.MovieTitle} - {ViewModel.SelectedTicket.RoomAndSeat}) không?",
            "Xác nhận hủy vé",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm == MessageBoxResult.Yes)
        {
            ViewModel.CancelSelectedTicket();
        }
    }
}
