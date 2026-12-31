using System.Globalization;
using System.Printing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using CinemaManageProject.Data;

namespace CinemaManageProject.Helpers;

public sealed record PrintableTicketData(
    string TicketCode,
    string OrderCode,
    string MovieTitle,
    string AgeRating,
    string RoomName,
    string Format,
    string SeatCode,
    string SeatTypeDisplay,
    string StartTimeDisplay,
    decimal UnitPrice,
    string PaymentDisplay,
    string ChannelDisplay,
    string CustomerName,
    string StatusDisplay);

public sealed record PrintableReceiptData(
    string OrderCode,
    string CreatedAtDisplay,
    string StaffDisplay,
    string CustomerDisplay,
    string PaymentDisplay,
    string ChannelDisplay,
    string StatusDisplay,
    decimal SubTotalAmount,
    int PointsUsed,
    decimal DiscountAmount,
    decimal TotalAmount,
    bool IsCashPayment,
    decimal CashReceived,
    decimal ChangeAmount,
    string? Note,
    IReadOnlyList<PrintableTicketData> Tickets);

/// <summary>
/// Dựng tài liệu WPF FlowDocument (cuống vé có mã QR, phiếu hóa đơn POS, báo cáo doanh thu) và hỗ trợ In / Xuất PDF.
/// </summary>
public static class TicketPrintHelper
{
    private static readonly SolidColorBrush InkPrimary = FreezeBrush(Color.FromRgb(0x18, 0x16, 0x14));
    private static readonly SolidColorBrush InkMuted = FreezeBrush(Color.FromRgb(0x5F, 0x5A, 0x52));
    private static readonly SolidColorBrush AccentDark = FreezeBrush(Color.FromRgb(0xB8, 0x7A, 0x14));
    private static readonly SolidColorBrush CardFill = FreezeBrush(Color.FromRgb(0xFA, 0xF8, 0xF4));
    private static readonly SolidColorBrush DarkHeaderBg = FreezeBrush(Color.FromRgb(0x1C, 0x1A, 0x18));
    private static readonly SolidColorBrush LightHeaderFg = FreezeBrush(Color.FromRgb(0xEF, 0xE9, 0xDE));
    private static readonly SolidColorBrush AmberFg = FreezeBrush(Color.FromRgb(0xE5, 0xA9, 0x3C));
    private static readonly SolidColorBrush HairlineBrush = FreezeBrush(Color.FromRgb(0xD8, 0xD1, 0xC5));
    private static readonly FontFamily PrintFont = new("Segoe UI");

    public static FlowDocument BuildSingleTicketDocument(PrintableTicketData ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);

        FlowDocument doc = CreateBaseDocument(pageWidth: 520d, padding: new Thickness(28));
        doc.Blocks.Add(BuildTicketStubContainer(ticket));
        doc.Blocks.Add(CreateFooterParagraph("Quét mã QR hoặc đọc mã vé tại cổng soát vé trước giờ chiếu 15 phút."));
        return doc;
    }

    public static FlowDocument BuildPosReceiptAndTicketsDocument(PrintableReceiptData receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);

        FlowDocument doc = CreateBaseDocument(pageWidth: 560d, padding: new Thickness(28));

        // 1. Tiêu đề hóa đơn
        doc.Blocks.Add(BuildBrandBanner("PHIẾU HÓA ĐƠN BÁN VÉ", $"Mã hóa đơn: {receipt.OrderCode}  •  {receipt.CreatedAtDisplay}"));

        // 2. Thông tin chung
        var infoGrid = new Table { CellSpacing = 0, Margin = new Thickness(0, 12, 0, 12) };
        infoGrid.Columns.Add(new TableColumn { Width = new GridLength(160) });
        infoGrid.Columns.Add(new TableColumn { Width = GridLength.Auto });
        var infoGroup = new TableRowGroup();
        AddKeyValueRow(infoGroup, "Khách hàng", receipt.CustomerDisplay);
        AddKeyValueRow(infoGroup, "Kênh / Xử lý", $"{receipt.ChannelDisplay} • {receipt.StaffDisplay}");
        AddKeyValueRow(infoGroup, "Thanh toán", $"{receipt.PaymentDisplay} ({receipt.StatusDisplay})");
        if (!string.IsNullOrWhiteSpace(receipt.Note))
        {
            AddKeyValueRow(infoGroup, "Ghi chú", receipt.Note);
        }
        infoGrid.RowGroups.Add(infoGroup);
        doc.Blocks.Add(infoGrid);

        // 3. Bảng chi tiết tiền
        var totalTable = new Table
        {
            CellSpacing = 0,
            Margin = new Thickness(0, 4, 0, 16),
            BorderBrush = HairlineBrush,
            BorderThickness = new Thickness(1)
        };
        totalTable.Columns.Add(new TableColumn { Width = new GridLength(1, GridUnitType.Star) });
        totalTable.Columns.Add(new TableColumn { Width = new GridLength(160) });
        var totalGroup = new TableRowGroup();
        AddAmountRow(totalGroup, $"Tạm tính ({receipt.Tickets.Count} vé)", FormatHelper.FormatVnd(receipt.SubTotalAmount), isBold: false);
        if (receipt.PointsUsed > 0 || receipt.DiscountAmount > 0m)
        {
            AddAmountRow(totalGroup, $"Giảm điểm thưởng ({receipt.PointsUsed} điểm)", $"-{FormatHelper.FormatVnd(receipt.DiscountAmount)}", isBold: false);
        }
        AddAmountRow(totalGroup, "TỔNG THANH TOÁN", FormatHelper.FormatVnd(receipt.TotalAmount), isBold: true, highlight: true);
        if (receipt.IsCashPayment)
        {
            AddAmountRow(totalGroup, "Tiền khách đưa", FormatHelper.FormatVnd(receipt.CashReceived), isBold: false);
            AddAmountRow(totalGroup, "Tiền thối lại", FormatHelper.FormatVnd(receipt.ChangeAmount), isBold: false);
        }
        totalTable.RowGroups.Add(totalGroup);
        doc.Blocks.Add(totalTable);

        // 4. Các cuống vé kèm QR
        if (receipt.Tickets.Count > 0)
        {
            doc.Blocks.Add(new Paragraph(new Run($"CUỐNG VÉ ĐIỆN TỬ ({receipt.Tickets.Count} VÉ)"))
            {
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = InkMuted,
                Margin = new Thickness(0, 4, 0, 8)
            });

            foreach (PrintableTicketData ticket in receipt.Tickets)
            {
                doc.Blocks.Add(BuildTicketStubContainer(ticket));
            }
        }

        doc.Blocks.Add(CreateFooterParagraph("Cảm ơn quý khách đã chọn CINEVERSE CINEMA. Chúc quý khách xem phim vui vẻ!"));
        return doc;
    }

    public static FlowDocument BuildRevenueSummaryDocument(RevenueReportSnapshot report)
    {
        ArgumentNullException.ThrowIfNull(report);

        FlowDocument doc = CreateBaseDocument(pageWidth: 793d, padding: new Thickness(36));

        doc.Blocks.Add(BuildBrandBanner(
            "BÁO CÁO TÓM TẮT DOANH THU",
            $"Bộ lọc: {report.FilterSummary}  •  Xuất lúc {report.GeneratedAt.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}"));

        // 1. Bảng KPI
        doc.Blocks.Add(CreateSectionHeading("1. Tổng hợp doanh thu & hóa đơn"));
        var kpiTable = CreateDataTable([260, 170, 280]);
        var kpiGroup = new TableRowGroup();
        AddStyledHeaderRow(kpiGroup, ["Chỉ tiêu", "Giá trị", "Chi tiết"]);
        AddStyledDataRow(kpiGroup, ["Doanh thu hiệu lực (lọc)", FormatHelper.FormatVnd(report.FilteredRevenue), $"{report.TotalFilteredOrders} hóa đơn • {report.EffectiveTicketsCount} vé hiệu lực"], rightAlignCol: 1, isAccentRow: true);
        AddStyledDataRow(kpiGroup, ["Doanh thu toàn rạp", FormatHelper.FormatVnd(report.GlobalRevenue), $"Hôm nay: {FormatHelper.FormatVnd(report.TodayRevenue)}"], rightAlignCol: 1);
        AddStyledDataRow(kpiGroup, ["Kênh tại quầy (POS)", FormatHelper.FormatVnd(report.CounterRevenue), $"{report.CounterOrdersCount} đơn hiệu lực"], rightAlignCol: 1);
        AddStyledDataRow(kpiGroup, ["Kênh tự đặt (Online)", FormatHelper.FormatVnd(report.SelfServiceRevenue), $"{report.SelfServiceOrdersCount} đơn hiệu lực"], rightAlignCol: 1);
        AddStyledDataRow(kpiGroup, ["Hóa đơn đã hủy", FormatHelper.FormatVnd(report.CancelledAmount), $"{report.CancelledOrdersCount} đơn hủy"], rightAlignCol: 1);
        kpiTable.RowGroups.Add(kpiGroup);
        doc.Blocks.Add(kpiTable);

        // 2. Cơ cấu PTTT
        doc.Blocks.Add(CreateSectionHeading("2. Cơ cấu phương thức thanh toán"));
        var payTable = CreateDataTable([240, 120, 120, 230]);
        var payGroup = new TableRowGroup();
        AddStyledHeaderRow(payGroup, ["Phương thức", "Số đơn", "Tỷ trọng", "Doanh thu"]);
        foreach (RevenueReportPaymentRow p in report.PaymentBreakdowns)
        {
            string share = $"{Math.Round(p.ShareRatio * 100d, 1, MidpointRounding.AwayFromZero).ToString("0.#", CultureInfo.InvariantCulture)}%";
            AddStyledDataRow(payGroup, [p.MethodLabel, p.OrderCount.ToString(CultureInfo.InvariantCulture), share, FormatHelper.FormatVnd(p.RevenueAmount)], rightAlignCol: 3);
        }
        payTable.RowGroups.Add(payGroup);
        doc.Blocks.Add(payTable);

        // 3. Doanh thu theo phim
        doc.Blocks.Add(CreateSectionHeading("3. Doanh thu phân bổ theo phim"));
        if (report.MovieRevenues.Count == 0)
        {
            doc.Blocks.Add(new Paragraph(new Run("Không có dữ liệu doanh thu theo phim cho bộ lọc hiện tại."))
            {
                Foreground = InkMuted,
                FontSize = 11,
                Margin = new Thickness(0, 0, 0, 12)
            });
        }
        else
        {
            var movieTable = CreateDataTable([44, 340, 96, 86, 144]);
            var movieGroup = new TableRowGroup();
            AddStyledHeaderRow(movieGroup, ["#", "Tên phim", "Số vé", "Tỷ trọng", "Thực thu"]);
            int rank = 1;
            foreach (RevenueReportMovieRow m in report.MovieRevenues.Take(15))
            {
                AddStyledDataRow(
                    movieGroup,
                    [rank++.ToString(CultureInfo.InvariantCulture), m.MovieTitle, $"{m.TicketCount} vé", m.ShareText, FormatHelper.FormatVnd(m.RevenueAmount)],
                    rightAlignCol: 4);
            }
            movieTable.RowGroups.Add(movieGroup);
            doc.Blocks.Add(movieTable);
        }

        // 4. Hóa đơn tiêu biểu (tối đa 25 dòng để bản in gọn)
        doc.Blocks.Add(CreateSectionHeading($"4. Danh sách hóa đơn ({Math.Min(report.Orders.Count, 25)}/{report.Orders.Count} đơn mới nhất)"));
        if (report.Orders.Count == 0)
        {
            doc.Blocks.Add(new Paragraph(new Run("Không có hóa đơn phù hợp bộ lọc.")) { Foreground = InkMuted, FontSize = 11 });
        }
        else
        {
            var orderTable = CreateDataTable([132, 108, 136, 74, 96, 94, 70]);
            var orderGroup = new TableRowGroup();
            AddStyledHeaderRow(orderGroup, ["Mã HĐ", "Thời gian", "Khách hàng", "Kênh", "PTTT", "Thực thu", "Trạng thái"]);
            foreach (AdminOrderSummaryRow o in report.Orders.Take(25))
            {
                AddStyledDataRow(
                    orderGroup,
                    [o.OrderCode, o.CreatedAtDisplay, o.CustomerName, o.BookingChannelDisplay, o.PaymentDisplay, o.TotalAmountText, o.StatusDisplay],
                    rightAlignCol: 5);
            }
            orderTable.RowGroups.Add(orderGroup);
            doc.Blocks.Add(orderTable);
        }

        doc.Blocks.Add(CreateFooterParagraph("Báo cáo được tạo tự động từ hệ thống quản lý rạp chiếu phim CINEVERSE CINEMA."));
        return doc;
    }

    /// <summary>
    /// Mở hộp thoại in chuẩn của Windows (có thể chọn máy in vật lý hoặc máy in PDF).
    /// </summary>
    public static bool PrintWithDialog(FlowDocument document, string jobTitle, out string? message)
    {
        message = null;
        try
        {
            var dialog = new PrintDialog();
            if (dialog.ShowDialog() != true)
            {
                return false;
            }

            PrintFlowDocument(document, dialog, jobTitle);
            message = "Đã gửi tài liệu tới máy in thành công.";
            return true;
        }
        catch (Exception ex) when (ex is PrintSystemException or InvalidOperationException)
        {
            message = $"Không thể kết nối máy in trên hệ thống: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// Xuất nhanh PDF bằng máy in ảo Microsoft Print to PDF tích hợp sẵn trên Windows 10/11.
    /// </summary>
    public static bool ExportPdfWithMicrosoftPrinter(FlowDocument document, string jobTitle, out string? message)
    {
        message = null;
        try
        {
            using var printServer = new LocalPrintServer();
            PrintQueue? pdfQueue = printServer
                .GetPrintQueues([EnumeratedPrintQueueTypes.Local, EnumeratedPrintQueueTypes.Connections])
                .FirstOrDefault(q => q.Name.Contains("Microsoft Print to PDF", StringComparison.OrdinalIgnoreCase));

            if (pdfQueue is null)
            {
                message = "Máy tính chưa bật máy in ảo \"Microsoft Print to PDF\". Hãy dùng nút \"In ngay\" để chọn máy in PDF khác.";
                return false;
            }

            var dialog = new PrintDialog { PrintQueue = pdfQueue };
            PrintFlowDocument(document, dialog, jobTitle);
            message = "Đã mở hộp thoại lưu tệp PDF qua Microsoft Print to PDF.";
            return true;
        }
        catch (Exception ex) when (ex is PrintSystemException or InvalidOperationException)
        {
            message = $"Không thể xuất PDF qua Microsoft Print to PDF: {ex.Message}";
            return false;
        }
    }

    private static void PrintFlowDocument(FlowDocument document, PrintDialog dialog, string jobTitle)
    {
        double previousWidth = document.PageWidth;
        double previousHeight = document.PageHeight;
        double previousColWidth = document.ColumnWidth;

        try
        {
            document.PageWidth = dialog.PrintableAreaWidth;
            document.PageHeight = dialog.PrintableAreaHeight;
            document.ColumnWidth = dialog.PrintableAreaWidth;
            IDocumentPaginatorSource paginatorSource = document;
            dialog.PrintDocument(paginatorSource.DocumentPaginator, jobTitle);
        }
        finally
        {
            document.PageWidth = previousWidth;
            document.PageHeight = previousHeight;
            document.ColumnWidth = previousColWidth;
        }
    }

    private static BlockUIContainer BuildTicketStubContainer(PrintableTicketData ticket)
    {
        ImageSource? qrImage = QrCodeHelper.TryCreateQrImage(ticket.TicketCode, pixelsPerModule: 8);

        var outer = new Border
        {
            Background = CardFill,
            BorderBrush = HairlineBrush,
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(0, 0, 0, 14),
            Padding = new Thickness(16)
        };

        var rootGrid = new Grid();
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        rootGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(126) });

        // Cột trái: thông tin suất chiếu & ghế
        var left = new StackPanel();
        left.Children.Add(new TextBlock
        {
            Text = "CINEVERSE CINEMA  •  VÉ XEM PHIM",
            FontFamily = PrintFont,
            FontSize = 10,
            FontWeight = FontWeights.SemiBold,
            Foreground = AccentDark
        });

        left.Children.Add(new TextBlock
        {
            Text = $"{ticket.MovieTitle} [{ticket.AgeRating}]",
            FontFamily = PrintFont,
            FontSize = 15,
            FontWeight = FontWeights.Bold,
            Foreground = InkPrimary,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 6)
        });

        left.Children.Add(new TextBlock
        {
            Text = $"{ticket.StartTimeDisplay}  •  {ticket.Format}",
            FontFamily = PrintFont,
            FontSize = 11.5,
            FontWeight = FontWeights.Medium,
            Foreground = InkPrimary,
            Margin = new Thickness(0, 0, 0, 4)
        });

        var seatBanner = new Border
        {
            Background = DarkHeaderBg,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 5, 10, 5),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 2, 0, 8),
            Child = new TextBlock
            {
                Text = $"{ticket.RoomName}  •  GHẾ {ticket.SeatCode} ({ticket.SeatTypeDisplay})",
                FontFamily = PrintFont,
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = AmberFg
            }
        };
        left.Children.Add(seatBanner);

        left.Children.Add(new TextBlock
        {
            Text = $"Giá vé: {FormatHelper.FormatVnd(ticket.UnitPrice)}  •  {ticket.PaymentDisplay} ({ticket.ChannelDisplay})",
            FontFamily = PrintFont,
            FontSize = 10.5,
            Foreground = InkPrimary,
            Margin = new Thickness(0, 0, 0, 2)
        });

        left.Children.Add(new TextBlock
        {
            Text = $"Hóa đơn: {ticket.OrderCode}  •  Khách: {ticket.CustomerName}",
            FontFamily = PrintFont,
            FontSize = 10,
            Foreground = InkMuted
        });

        Grid.SetColumn(left, 0);
        rootGrid.Children.Add(left);

        // Đường xé dọc giữa cuống vé và QR
        var divider = new Border
        {
            Width = 1,
            BorderBrush = HairlineBrush,
            BorderThickness = new Thickness(1, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        Grid.SetColumn(divider, 1);
        rootGrid.Children.Add(divider);

        // Cột phải: Mã QR + Mã vé chữ
        var right = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };

        if (qrImage is not null)
        {
            var qrFrame = new Border
            {
                Background = Brushes.White,
                BorderBrush = HairlineBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(4),
                Child = new Image
                {
                    Source = qrImage,
                    Width = 96,
                    Height = 96,
                    Stretch = Stretch.Uniform
                }
            };
            right.Children.Add(qrFrame);
        }

        right.Children.Add(new TextBlock
        {
            Text = ticket.TicketCode,
            FontFamily = PrintFont,
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Foreground = InkPrimary,
            HorizontalAlignment = HorizontalAlignment.Center,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0)
        });

        right.Children.Add(new TextBlock
        {
            Text = ticket.StatusDisplay,
            FontFamily = PrintFont,
            FontSize = 9.5,
            Foreground = InkMuted,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 2, 0, 0)
        });

        Grid.SetColumn(right, 2);
        rootGrid.Children.Add(right);

        outer.Child = rootGrid;
        return new BlockUIContainer(outer);
    }

    private static BlockUIContainer BuildBrandBanner(string title, string subtitle)
    {
        var banner = new Border
        {
            Background = DarkHeaderBg,
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(16, 12, 16, 12),
            Margin = new Thickness(0, 0, 0, 12),
            Child = new StackPanel
            {
                Children =
                {
                    new TextBlock
                    {
                        Text = "CINEVERSE CINEMA",
                        FontFamily = PrintFont,
                        FontSize = 10,
                        FontWeight = FontWeights.SemiBold,
                        Foreground = AmberFg
                    },
                    new TextBlock
                    {
                        Text = title,
                        FontFamily = PrintFont,
                        FontSize = 16,
                        FontWeight = FontWeights.Bold,
                        Foreground = LightHeaderFg,
                        Margin = new Thickness(0, 2, 0, 2)
                    },
                    new TextBlock
                    {
                        Text = subtitle,
                        FontFamily = PrintFont,
                        FontSize = 10.5,
                        Foreground = LightHeaderFg,
                        Opacity = 0.82,
                        TextWrapping = TextWrapping.Wrap
                    }
                }
            }
        };

        return new BlockUIContainer(banner);
    }

    private static FlowDocument CreateBaseDocument(double pageWidth, Thickness padding)
    {
        return new FlowDocument
        {
            PageWidth = pageWidth,
            ColumnWidth = pageWidth,
            PagePadding = padding,
            Background = Brushes.White,
            Foreground = InkPrimary,
            FontFamily = PrintFont,
            FontSize = 11
        };
    }

    private static Paragraph CreateSectionHeading(string text) => new(new Run(text))
    {
        FontSize = 12,
        FontWeight = FontWeights.Bold,
        Foreground = InkPrimary,
        Margin = new Thickness(0, 12, 0, 6)
    };

    private static Paragraph CreateFooterParagraph(string text) => new(new Run(text))
    {
        FontSize = 10,
        FontStyle = FontStyles.Italic,
        Foreground = InkMuted,
        TextAlignment = TextAlignment.Center,
        Margin = new Thickness(0, 10, 0, 0)
    };

    private static Table CreateDataTable(double[] widths)
    {
        var table = new Table
        {
            CellSpacing = 0,
            Margin = new Thickness(0, 0, 0, 10),
            BorderBrush = HairlineBrush,
            BorderThickness = new Thickness(1)
        };

        foreach (double w in widths)
        {
            table.Columns.Add(new TableColumn { Width = new GridLength(w) });
        }

        return table;
    }

    private static void AddKeyValueRow(TableRowGroup group, string key, string value)
    {
        var row = new TableRow();
        row.Cells.Add(new TableCell(new Paragraph(new Run(key)) { Margin = new Thickness(0, 2, 8, 2), Foreground = InkMuted, FontSize = 10.5 }));
        row.Cells.Add(new TableCell(new Paragraph(new Run(value)) { Margin = new Thickness(0, 2, 0, 2), Foreground = InkPrimary, FontWeight = FontWeights.Medium, FontSize = 10.5 }));
        group.Rows.Add(row);
    }

    private static void AddAmountRow(TableRowGroup group, string label, string amount, bool isBold, bool highlight = false)
    {
        var row = new TableRow { Background = highlight ? CardFill : Brushes.Transparent };
        var leftCell = new TableCell(new Paragraph(new Run(label))
        {
            Margin = new Thickness(10, 6, 8, 6),
            FontWeight = isBold ? FontWeights.Bold : FontWeights.Normal,
            Foreground = InkPrimary,
            FontSize = isBold ? 12 : 10.5
        })
        { BorderBrush = HairlineBrush, BorderThickness = new Thickness(0, 0, 0, 1) };

        var rightCell = new TableCell(new Paragraph(new Run(amount))
        {
            Margin = new Thickness(8, 6, 10, 6),
            TextAlignment = TextAlignment.Right,
            FontWeight = isBold ? FontWeights.Bold : FontWeights.Medium,
            Foreground = highlight ? AccentDark : InkPrimary,
            FontSize = isBold ? 13 : 10.5
        })
        { BorderBrush = HairlineBrush, BorderThickness = new Thickness(0, 0, 0, 1) };

        row.Cells.Add(leftCell);
        row.Cells.Add(rightCell);
        group.Rows.Add(row);
    }

    private static void AddStyledHeaderRow(TableRowGroup group, string[] columns)
    {
        var row = new TableRow { Background = DarkHeaderBg };
        foreach (string col in columns)
        {
            row.Cells.Add(new TableCell(new Paragraph(new Run(col))
            {
                Margin = new Thickness(8, 6, 8, 6),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold,
                Foreground = LightHeaderFg
            }));
        }
        group.Rows.Add(row);
    }

    private static void AddStyledDataRow(TableRowGroup group, string[] values, int rightAlignCol = -1, bool isAccentRow = false)
    {
        var row = new TableRow { Background = isAccentRow ? CardFill : Brushes.White };
        for (int i = 0; i < values.Length; i++)
        {
            row.Cells.Add(new TableCell(new Paragraph(new Run(values[i]))
            {
                Margin = new Thickness(8, 5, 8, 5),
                FontSize = 10,
                FontWeight = isAccentRow && i == rightAlignCol ? FontWeights.Bold : FontWeights.Normal,
                Foreground = isAccentRow && i == rightAlignCol ? AccentDark : InkPrimary,
                TextAlignment = i == rightAlignCol ? TextAlignment.Right : TextAlignment.Left
            })
            { BorderBrush = HairlineBrush, BorderThickness = new Thickness(0, 0, 0, 1) });
        }
        group.Rows.Add(row);
    }

    private static SolidColorBrush FreezeBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
