using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CinemaManageProject.Helpers;

/// <summary>
/// Các hàm phụ trợ lưu, phân giải đường dẫn và nạp ảnh poster không khóa file.
/// </summary>
public static class PosterHelper
{
    public static string ResolvePosterFullPath(string storedPath)
        => Path.IsPathRooted(storedPath)
            ? storedPath
            : Path.Combine(AppContext.BaseDirectory, storedPath);

    public static ImageSource LoadPosterBitmap(string fullPath)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.UriSource = new Uri(fullPath, UriKind.Absolute);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Nạp ảnh poster an toàn từ đường dẫn đã lưu; trả về null nếu trống, thiếu file hoặc lỗi đọc ảnh.
    /// </summary>
    public static ImageSource? TryLoadPoster(string? storedPath)
    {
        if (string.IsNullOrWhiteSpace(storedPath))
        {
            return null;
        }

        try
        {
            string fullPath = ResolvePosterFullPath(storedPath);
            return File.Exists(fullPath) ? LoadPosterBitmap(fullPath) : null;
        }
        catch
        {
            return null;
        }
    }

    public static string SavePosterFile(string sourcePath)
    {
        string postersDir = Path.Combine(AppContext.BaseDirectory, "Posters");
        Directory.CreateDirectory(postersDir);

        string fileName = $"poster_{DateTime.Now:yyyyMMdd_HHmmss_fff}{Path.GetExtension(sourcePath)}";
        string destPath = Path.Combine(postersDir, fileName);
        File.Copy(sourcePath, destPath, overwrite: true);

        return Path.Combine("Posters", fileName);
    }

    /// <summary>
    /// Hỗ trợ Shift + cuộn ngang cho dải poster và chuyển tiếp cuộn dọc lên ScrollViewer cha.
    /// </summary>
    public static void HandleStripPreviewMouseWheel(ScrollViewer strip, object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Shift)
        {
            ScrollStripBy(strip, -e.Delta);
            e.Handled = true;
            return;
        }

        if (VisualTreeHelper.GetParent(strip) is UIElement parent)
        {
            e.Handled = true;
            parent.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
            {
                RoutedEvent = UIElement.MouseWheelEvent,
                Source = sender
            });
        }
    }

    public static void ScrollStripBy(ScrollViewer strip, double delta)
    {
        double target = Math.Clamp(strip.HorizontalOffset + delta, 0d, strip.ScrollableWidth);
        strip.ScrollToHorizontalOffset(target);
    }

    public static void UpdateStripScrollButtons(ScrollViewer strip, Button leftButton, Button rightButton)
    {
        leftButton.IsEnabled = strip.HorizontalOffset > 0.5d;
        rightButton.IsEnabled = strip.HorizontalOffset + 0.5d < strip.ScrollableWidth;
    }
}
