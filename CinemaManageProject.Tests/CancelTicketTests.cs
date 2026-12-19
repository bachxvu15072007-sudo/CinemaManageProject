using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using Dapper;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CinemaManageProject.Tests;

[Collection("CinemaDatabase")]
public sealed class CancelTicketTests
{
    private readonly CinemaDatabaseFixture _db;

    public CancelTicketTests(CinemaDatabaseFixture db)
    {
        _db = db;
        _db.ResetDatabase();
    }

    [Fact]
    public void CancelCustomerTicket_PartialThenFullCancel_UpdatesOrderStatusReleasesSeatAndRestoresSpent()
    {
        const int customerId = 1;
        BookingCustomerSummary before = BookingData.FindCustomerById(customerId)!;

        List<ShowtimeSeatRow> freeSeats = BookingData.LoadShowtimeSeatMap(showtimeId: 7)
            .Where(s => s.IsActive && !s.IsBooked)
            .Take(2)
            .ToList();
        Assert.Equal(2, freeSeats.Count);

        BookingCreateResult order = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: freeSeats.Select(s => s.SeatId).ToList(),
            StaffUserId: null,
            CustomerId: customerId,
            BookingChannel: "SelfService",
            PointsUsed: 20,
            PaymentMethod: "BankTransfer",
            CashReceived: 0m,
            Note: "Unit test hủy vé một phần và toàn phần"));
        Assert.True(order.Succeeded);

        List<CustomerMyTicketRow> tickets = BookingData.LoadMyTickets(customerId)
            .Where(t => t.OrderId == order.OrderId)
            .ToList();
        Assert.Equal(2, tickets.Count);

        // 1. Hủy vé đầu tiên -> Hóa đơn chuyển PartiallyRefunded và ghế lập tức trống trở lại
        CancelTicketResult cancelFirst = BookingData.CancelCustomerTicket(tickets[0].TicketId, customerId);
        Assert.True(cancelFirst.Succeeded);
        Assert.Equal("PartiallyRefunded", cancelFirst.NewOrderStatus);
        Assert.True(cancelFirst.RefundedAmount > 0m);

        ShowtimeSeatRow releasedSeat = BookingData.LoadShowtimeSeatMap(showtimeId: 7)
            .Single(s => s.SeatCode == tickets[0].SeatCode);
        Assert.False(releasedSeat.IsBooked);

        // 2. Hủy vé còn lại -> Hóa đơn chuyển Cancelled, hoàn nguyên điểm thưởng & tổng chi tiêu ban đầu
        CancelTicketResult cancelSecond = BookingData.CancelCustomerTicket(tickets[1].TicketId, customerId);
        Assert.True(cancelSecond.Succeeded);
        Assert.Equal("Cancelled", cancelSecond.NewOrderStatus);

        BookingCustomerSummary afterFullCancel = BookingData.FindCustomerById(customerId)!;
        Assert.Equal(before.TotalSpent, afterFullCancel.TotalSpent);
        Assert.Equal(before.LoyaltyPoints, afterFullCancel.LoyaltyPoints);
        Assert.Equal(before.Tier, afterFullCancel.Tier);

        using SqliteConnection conn = DatabaseHelper.OpenConnection();
        (string status, decimal totalAmount, int pointsUsed, decimal discountAmount) = conn.QuerySingle<(string, decimal, int, decimal)>(
            "SELECT Status, TotalAmount, PointsUsed, DiscountAmount FROM Orders WHERE OrderId = @id;",
            new { id = order.OrderId });
        Assert.Equal("Cancelled", status);
        Assert.Equal(0m, totalAmount);
        Assert.Equal(0, pointsUsed);
        Assert.Equal(0m, discountAmount);
    }

    [Fact]
    public void CancelCustomerTicket_PartialCancelWithPoints_RefundsProportionalPointsWithoutLoss()
    {
        const int customerId = 1;
        BookingCustomerSummary before = BookingData.FindCustomerById(customerId)!;

        // 2 ghế Standard Phòng 1 (80.000đ/ghế = 160.000đ), đổi tối đa 50% = 80 điểm -> thanh toán 80.000đ
        List<ShowtimeSeatRow> stdSeats = BookingData.LoadShowtimeSeatMap(showtimeId: 7)
            .Where(s => s.IsActive && !s.IsBooked && s.SeatType == "Standard")
            .Take(2)
            .ToList();
        Assert.Equal(2, stdSeats.Count);

        BookingCreateResult order = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: stdSeats.Select(s => s.SeatId).ToList(),
            StaffUserId: null,
            CustomerId: customerId,
            BookingChannel: "SelfService",
            PointsUsed: 80,
            PaymentMethod: "BankTransfer",
            CashReceived: 0m,
            Note: "Test hoàn điểm tỷ lệ khi hủy 1 phần"));
        Assert.True(order.Succeeded);
        Assert.Equal(80000m, order.TotalAmount);
        Assert.Equal(8, order.EarnedPoints);

        List<CustomerMyTicketRow> tickets = BookingData.LoadMyTickets(customerId)
            .Where(t => t.OrderId == order.OrderId)
            .ToList();

        CancelTicketResult partial = BookingData.CancelCustomerTicket(tickets[0].TicketId, customerId);
        Assert.True(partial.Succeeded);
        Assert.Equal("PartiallyRefunded", partial.NewOrderStatus);
        Assert.Equal(40000m, partial.RefundedAmount);

        // Giữ 1 vé 80.000đ dùng 40 điểm (trả 40.000đ, tích 4 điểm) -> điểm cuối phải đúng: before - 40 + 4
        BookingCustomerSummary afterPartial = BookingData.FindCustomerById(customerId)!;
        Assert.Equal(before.LoyaltyPoints - 40 + 4, afterPartial.LoyaltyPoints);
        Assert.Equal(before.TotalSpent + 40000m, afterPartial.TotalSpent);

        using SqliteConnection conn = DatabaseHelper.OpenConnection();
        (decimal remTotal, int remPoints, decimal remDiscount) = conn.QuerySingle<(decimal, int, decimal)>(
            "SELECT TotalAmount, PointsUsed, DiscountAmount FROM Orders WHERE OrderId = @id;",
            new { id = order.OrderId });
        Assert.Equal(40000m, remTotal);
        Assert.Equal(40, remPoints);
        Assert.Equal(40000m, remDiscount);
    }

    [Fact]
    public void CancelCustomerTicket_CheckedInTicket_IsRejected()
    {
        CustomerMyTicketRow checkedInTicket = BookingData.LoadMyTickets(customerId: 1)
            .First(t => t.IsCheckedIn);

        CancelTicketResult result = BookingData.CancelCustomerTicket(checkedInTicket.TicketId, customerId: 1);

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public void CancelCustomerTicket_TicketOwnedByAnotherCustomer_IsRejected()
    {
        CustomerMyTicketRow khach1BookedTicket = BookingData.LoadMyTickets(customerId: 1)
            .First(t => t.IsPending);

        // Khách #2 cố hủy vé thuộc Khách #1 phải bị chặn
        CancelTicketResult result = BookingData.CancelCustomerTicket(khach1BookedTicket.TicketId, customerId: 2);

        Assert.False(result.Succeeded);
        Assert.Contains("không tìm thấy", result.ErrorMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CancelCustomerTicket_AlreadyCancelledTicket_IsRejected()
    {
        CustomerMyTicketRow booked = BookingData.LoadMyTickets(customerId: 1).First(t => t.IsPending);

        CancelTicketResult first = BookingData.CancelCustomerTicket(booked.TicketId, customerId: 1);
        Assert.True(first.Succeeded);

        CancelTicketResult second = BookingData.CancelCustomerTicket(booked.TicketId, customerId: 1);
        Assert.False(second.Succeeded);
    }
}
