using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.ViewModels.Customer;

namespace CinemaManageProject.Views.Customer;

public partial class CustomerDashboardView : UserControl
{
    private const double StripScrollStep = 360d;

    public CustomerDashboardView()
    {
        InitializeComponent();
    }

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || DataContext is not CustomerDashboardViewModel vm)
        {
            return;
        }

        string filter = btn.Name switch
        {
            nameof(FilterNowShowingButton) => nameof(MovieStatus.NowShowing),
            nameof(FilterComingSoonButton) => nameof(MovieStatus.ComingSoon),
            _ => "All"
        };

        vm.SetFilter(filter);
        PosterStripScrollViewer.ScrollToHorizontalOffset(0);
    }

    private void OnMovieCardClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: CustomerMovieRow movie }
            && DataContext is CustomerDashboardViewModel vm)
        {
            vm.SelectMovie(movie);
        }
    }

    private void OnScrollLeftClick(object sender, RoutedEventArgs e) => PosterHelper.ScrollStripBy(PosterStripScrollViewer, -StripScrollStep);
    private void OnScrollRightClick(object sender, RoutedEventArgs e) => PosterHelper.ScrollStripBy(PosterStripScrollViewer, StripScrollStep);
    private void OnPosterStripScrollChanged(object sender, ScrollChangedEventArgs e) => PosterHelper.UpdateStripScrollButtons(PosterStripScrollViewer, ScrollLeftButton, ScrollRightButton);
    private void OnPosterStripPreviewMouseWheel(object sender, MouseWheelEventArgs e) => PosterHelper.HandleStripPreviewMouseWheel(PosterStripScrollViewer, sender, e);
}
