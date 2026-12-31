using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using QRCoder;

namespace CinemaManageProject.Helpers;

/// <summary>
/// Tạo mã QR thuần C# (QRCoder, MIT) cho cuống vé điện tử và bản in PDF/giấy mà không cần GDI+.
/// </summary>
public static class QrCodeHelper
{
    /// <summary>
    /// Sinh mảng byte ảnh PNG của mã QR từ chuỗi payload (thường là TicketCode).
    /// </summary>
    public static byte[] GenerateQrPngBytes(string payload, int pixelsPerModule = 8)
    {
        string clean = (payload ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(clean))
        {
            throw new ArgumentException("Nội dung mã QR không được để trống.", nameof(payload));
        }

        int ppm = Math.Clamp(pixelsPerModule, 2, 24);
        using var generator = new QRCodeGenerator();
        using QRCodeData qrData = generator.CreateQrCode(clean, QRCodeGenerator.ECCLevel.M);
        using var pngQr = new PngByteQRCode(qrData);
        return pngQr.GetGraphic(ppm);
    }

    /// <summary>
    /// Sinh WPF BitmapImage đã đóng băng (frozen) sẵn sàng bind trực tiếp lên UI hoặc nhúng vào FlowDocument.
    /// </summary>
    public static ImageSource? TryCreateQrImage(string? payload, int pixelsPerModule = 8)
    {
        if (string.IsNullOrWhiteSpace(payload))
        {
            return null;
        }

        try
        {
            byte[] pngBytes = GenerateQrPngBytes(payload, pixelsPerModule);
            using var ms = new MemoryStream(pngBytes);
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.StreamSource = ms;
            bitmap.EndInit();
            bitmap.Freeze();
            return bitmap;
        }
        catch
        {
            return null;
        }
    }
}
