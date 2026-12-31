using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CinemaManageProject.Models;
using CinemaManageProject.ViewModels.Staff;

namespace CinemaManageProject.Views.Staff;

public partial class StaffCheckInView : UserControl
{
    public StaffCheckInView()
    {
        InitializeComponent();
    }

    private StaffCheckInViewModel? ViewModel => DataContext as StaffCheckInViewModel;

    private void OnTicketCodeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            ViewModel?.LookupTicket();
        }
    }

    private void OnLookupClick(object sender, RoutedEventArgs e) => ViewModel?.LookupTicket();
    private void OnConfirmCheckInClick(object sender, RoutedEventArgs e) => ViewModel?.ConfirmCurrentTicketCheckIn();
    private void OnClearClick(object sender, RoutedEventArgs e) => ViewModel?.ClearLookup();

    private void OnSwapSeatClick(object sender, RoutedEventArgs e) => ViewModel?.SwapCurrentTicketSeat();

    private void OnCancelTicketByStaffClick(object sender, RoutedEventArgs e)
    {
        if (ViewModel?.CurrentTicket is null)
        {
            return;
        }

        MessageBoxResult confirm = MessageBox.Show(
            $"Xác nhận hủy vé {ViewModel.CurrentTicket.TicketCode} ({ViewModel.CurrentTicket.RoomAndSeat}) tại quầy?\nGhế sẽ được giải phóng ngay và hệ thống tự tính hoàn tiền/điểm.",
            "Xác nhận hủy vé tại quầy",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm == MessageBoxResult.Yes)
        {
            ViewModel.CancelCurrentTicketByStaff();
        }
    }

    private void OnFilterBookedClick(object sender, RoutedEventArgs e) => ViewModel?.SetStatusFilter(nameof(TicketStatus.Booked));
    private void OnFilterCheckedInClick(object sender, RoutedEventArgs e) => ViewModel?.SetStatusFilter(nameof(TicketStatus.CheckedIn));
    private void OnFilterCancelledClick(object sender, RoutedEventArgs e) => ViewModel?.SetStatusFilter(nameof(TicketStatus.Cancelled));
    private void OnFilterAllClick(object sender, RoutedEventArgs e) => ViewModel?.SetStatusFilter("All");
}
