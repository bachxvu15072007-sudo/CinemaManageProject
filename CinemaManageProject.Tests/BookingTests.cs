using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.ViewModels;
using Dapper;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CinemaManageProject.Tests;

[Collection("CinemaDatabase")]
public sealed class BookingTests
{
    private readonly CinemaDatabaseFixture _db;

    public BookingTests(CinemaDatabaseFixture db)
    {
        _db = db;
        _db.ResetDatabase();
    }

    [Fact]
    public void CreateOrder_CounterCashWithPoints_CreatesOrderTicketsAndUpdatesCustomer()
    {
        // Suất 7: Phòng 1 - 2D (Base=80.000, Surcharge=0) -> Standard=80.000, VIP=100.000
        List<ShowtimeSeatRow> seats = BookingData.LoadShowtimeSeatMap(showtimeId: 7);
        ShowtimeSeatRow freeStd = seats.First(s => s.IsActive && !s.IsBooked && s.SeatType == "Standard");
        ShowtimeSeatRow freeVip = seats.First(s => s.IsActive && !s.IsBooked && s.SeatType == "VIP");
        BookingCustomerSummary khachBefore = BookingData.FindCustomerByPhone("0901000001")!;

        BookingCreateResult result = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeStd.SeatId, freeVip.SeatId],
            StaffUserId: 2,
            CustomerId: khachBefore.CustomerId,
            BookingChannel: "Counter",
            PointsUsed: 20,
            PaymentMethod: "Cash",
            CashReceived: 200000m,
            Note: "Unit test đặt vé tại quầy"));

        Assert.True(result.Succeeded);
        Assert.True(result.OrderId > 0);
        Assert.StartsWith("HD-", result.OrderCode);
        Assert.Equal(2, result.TicketCodes.Count);
        Assert.Equal(180000m, result.SubTotalAmount);
        Assert.Equal(20000m, result.DiscountAmount);
        Assert.Equal(160000m, result.TotalAmount);
        Assert.Equal(40000m, result.ChangeAmount);
        Assert.Equal(16, result.EarnedPoints);

        BookingCustomerSummary khachAfter = BookingData.FindCustomerById(khachBefore.CustomerId)!;
        Assert.Equal(khachBefore.LoyaltyPoints - 20 + 16, khachAfter.LoyaltyPoints);
        Assert.Equal(khachBefore.TotalSpent + 160000m, khachAfter.TotalSpent);

        // Kiểm tra ghế vừa đặt đã chuyển sang IsBooked
        List<ShowtimeSeatRow> seatsAfter = BookingData.LoadShowtimeSeatMap(showtimeId: 7);
        Assert.True(seatsAfter.Single(s => s.SeatId == freeStd.SeatId).IsBooked);
        Assert.True(seatsAfter.Single(s => s.SeatId == freeVip.SeatId).IsBooked);
    }

    [Fact]
    public void CreateOrder_SelfServiceOnline_CreatesOrderWithNullStaff()
    {
        List<ShowtimeSeatRow> seats = BookingData.LoadShowtimeSeatMap(showtimeId: 7);
        ShowtimeSeatRow freeSeat = seats.First(s => s.IsActive && !s.IsBooked && s.SeatType == "Standard");

        BookingCreateResult result = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeSeat.SeatId],
            StaffUserId: null,
            CustomerId: 1,
            BookingChannel: "SelfService",
            PointsUsed: 0,
            PaymentMethod: "EWallet",
            CashReceived: 0m,
            Note: "Unit test tự đặt online"));

        Assert.True(result.Succeeded);
        Assert.Single(result.TicketCodes);
        Assert.Equal(80000m, result.TotalAmount);

        using SqliteConnection conn = DatabaseHelper.OpenConnection();
        string channel = conn.QuerySingle<string>("SELECT BookingChannel FROM Orders WHERE OrderId = @id;", new { id = result.OrderId });
        int? staffId = conn.QuerySingle<int?>("SELECT StaffUserId FROM Orders WHERE OrderId = @id;", new { id = result.OrderId });

        Assert.Equal("SelfService", channel);
        Assert.Null(staffId);
    }

    [Fact]
    public void CreateOrder_MaintenanceSeat_IsRejected()
    {
        // Phòng 1 có ghế B1 đang bảo trì (IsActive = 0)
        ShowtimeSeatRow maintSeat = BookingData.LoadShowtimeSeatMap(showtimeId: 7).First(s => !s.IsActive);

        BookingCreateResult result = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [maintSeat.SeatId],
            StaffUserId: 2,
            CustomerId: null,
            BookingChannel: "Counter",
            PointsUsed: 0,
            PaymentMethod: "Cash",
            CashReceived: 200000m,
            Note: null));

        Assert.False(result.Succeeded);
        Assert.Contains("bảo trì", result.ErrorMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CreateOrder_AlreadyBookedSeat_IsRejected()
    {
        ShowtimeSeatRow freeSeat = BookingData.LoadShowtimeSeatMap(showtimeId: 7).First(s => s.IsActive && !s.IsBooked);

        BookingCreateResult first = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeSeat.SeatId],
            StaffUserId: 2,
            CustomerId: null,
            BookingChannel: "Counter",
            PointsUsed: 0,
            PaymentMethod: "Cash",
            CashReceived: 100000m,
            Note: null));
        Assert.True(first.Succeeded);

        // Đặt lại chính ghế đó lần thứ 2 phải bị chặn trong SqliteTransaction
        BookingCreateResult second = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeSeat.SeatId],
            StaffUserId: 2,
            CustomerId: null,
            BookingChannel: "Counter",
            PointsUsed: 0,
            PaymentMethod: "Cash",
            CashReceived: 100000m,
            Note: null));

        Assert.False(second.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(second.ErrorMessage));
    }

    [Fact]
    public void CreateOrder_SelfServiceWithCash_IsRejected()
    {
        ShowtimeSeatRow freeSeat = BookingData.LoadShowtimeSeatMap(showtimeId: 7).First(s => s.IsActive && !s.IsBooked);

        BookingCreateResult result = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeSeat.SeatId],
            StaffUserId: null,
            CustomerId: 1,
            BookingChannel: "SelfService",
            PointsUsed: 0,
            PaymentMethod: "Cash",
            CashReceived: 100000m,
            Note: null));

        Assert.False(result.Succeeded);
    }

    [Fact]
    public void CreateOrder_ExceedingMaxSeatsPerOrder_IsRejected()
    {
        List<int> elevenSeatIds = BookingData.LoadShowtimeSeatMap(showtimeId: 7)
            .Where(s => s.IsActive && !s.IsBooked)
            .Take(BookingData.MaxSeatsPerOrder + 1)
            .Select(s => s.SeatId)
            .ToList();

        Assert.Equal(11, elevenSeatIds.Count);

        BookingCreateResult result = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: elevenSeatIds,
            StaffUserId: 2,
            CustomerId: null,
            BookingChannel: "Counter",
            PointsUsed: 0,
            PaymentMethod: "BankTransfer",
            CashReceived: 0m,
            Note: null));

        Assert.False(result.Succeeded);
        Assert.Contains("tối đa", result.ErrorMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EndedMovie_IsExcludedFromOpenShowtimesAndBlockedFromBooking()
    {
        int movieIdOfShowtime7;
        using (SqliteConnection conn = DatabaseHelper.OpenConnection())
        {
            movieIdOfShowtime7 = conn.QuerySingle<int>("SELECT MovieId FROM Showtimes WHERE ShowtimeId = 7;");
            conn.Execute("UPDATE Movies SET Status = 'Ended' WHERE MovieId = @mid;", new { mid = movieIdOfShowtime7 });
        }

        Assert.DoesNotContain(BookingData.LoadOpenShowtimes(), s => s.ShowtimeId == 7);
        Assert.DoesNotContain(DashboardData.LoadStaffDashboard(2).OpenShowtimes, s => s.MovieTitle == MovieData.LoadAllMovies().Single(m => m.MovieId == movieIdOfShowtime7).Title);

        ShowtimeSeatRow freeSeat = BookingData.LoadShowtimeSeatMap(showtimeId: 7).First(s => s.IsActive && !s.IsBooked);
        BookingCreateResult result = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeSeat.SeatId],
            StaffUserId: 2,
            CustomerId: null,
            BookingChannel: "Counter",
            PointsUsed: 0,
            PaymentMethod: "Cash",
            CashReceived: 200000m,
            Note: null));

        Assert.False(result.Succeeded);
        Assert.Contains("ngừng chiếu", result.ErrorMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void StaffPosAndCustomerBrowse_BlankPointsInput_TreatsAsZeroAndCompletesOrder()
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            Models.User? prevUser = App.CurrentUser;
            try
            {
                // 1. Staff POS với ô điểm để trống
                App.CurrentUser = AuthData.Authenticate("staff1", "Staff@123").User;
                var posVm = new ViewModels.Staff.StaffPosViewModel();
                posVm.SelectedShowtime = posVm.Showtimes.First(s => s.ShowtimeId == 7);
                BookingSeatCellItem posSeat = posVm.SeatRows.SelectMany(r => r.Seats).First(s => s.IsActive && !s.IsBooked);
                posVm.ToggleSeat(posSeat);
                posVm.CustomerPhoneInput = "0901000001";
                posVm.LookupCustomer();
                posVm.PointsToUseText = "   ";
                posVm.SetExactCash();
                posVm.CompleteSale();

                Assert.False(posVm.HasError, posVm.ErrorMessage);
                Assert.True(posVm.HasSuccess);

                // 2. Customer Self-Booking với ô điểm để trống
                App.CurrentUser = AuthData.Authenticate("khach1", "Khach@123").User;
                var browseVm = new ViewModels.Customer.CustomerBrowseViewModel();
                browseVm.SelectedMovie = browseVm.Movies.First(m => m.OpenShowtimesCount > 0);
                BookingSeatCellItem custSeat = browseVm.SeatRows.SelectMany(r => r.Seats).First(s => s.IsActive && !s.IsBooked);
                browseVm.ToggleSeat(custSeat);
                browseVm.PointsToUseText = string.Empty;
                browseVm.ConfirmBooking();

                Assert.False(browseVm.HasError, browseVm.ErrorMessage);
                Assert.True(browseVm.HasSuccess);
            }
            catch (Exception ex)
            {
                captured = ex;
            }
            finally
            {
                App.CurrentUser = prevUser;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (captured is not null)
        {
            throw captured;
        }
    }
}
