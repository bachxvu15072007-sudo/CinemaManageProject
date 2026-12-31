using System.Globalization;
using System.IO;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.ViewModels;
using CinemaManageProject.ViewModels.Admin;
using Dapper;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CinemaManageProject.Tests;

[Collection("CinemaDatabase")]
public sealed class RoleAccessAndReportingTests
{
    private readonly CinemaDatabaseFixture _db;

    public RoleAccessAndReportingTests(CinemaDatabaseFixture db)
    {
        _db = db;
        _db.ResetDatabase();
    }

    [Theory]
    [InlineData("admin", "Admin@123", new[] { "dashboard", "movies", "rooms", "showtimes", "orders", "users", "profile" })]
    [InlineData("staff1", "Staff@123", new[] { "dashboard", "pos", "checkin", "customers", "profile" })]
    [InlineData("khach1", "Khach@123", new[] { "dashboard", "browse", "mytickets", "profile" })]
    public void MainViewModel_SidebarNavigation_ExposesOnlyMenusAllowedForRole(
        string username,
        string password,
        string[] expectedMenuKeys)
    {
        AuthResult auth = AuthData.Authenticate(username, password);
        Assert.True(auth.Succeeded);

        string[] actualKeys = [];
        RunOnStaThread(() =>
        {
            User? previous = App.CurrentUser;
            try
            {
                App.CurrentUser = auth.User;
                var mainVm = new MainViewModel();
                actualKeys = mainVm.MenuItems.Select(m => m.Key).ToArray();
            }
            finally
            {
                App.CurrentUser = previous;
            }
        });

        Assert.Equal(expectedMenuKeys, actualKeys);
    }

    [Theory]
    [InlineData("Counter", null, 1, "Cash")]            // Quầy thiếu StaffUserId
    [InlineData("SelfService", null, null, "EWallet")]  // Online thiếu CustomerId
    [InlineData("SelfService", null, 1, "Cash")]        // Online cấm thanh toán tiền mặt
    [InlineData("UnknownChannel", 2, 1, "Cash")]        // Kênh đặt không hợp lệ
    [InlineData("Counter", 2, 1, "Crypto")]             // PTTT không hợp lệ
    public void CreateOrder_EnforcesChannelAndPaymentRoleRules(
        string channel,
        int? staffUserId,
        int? customerId,
        string paymentMethod)
    {
        ShowtimeSeatRow freeSeat = BookingData.LoadShowtimeSeatMap(showtimeId: 7).First(s => s.IsActive && !s.IsBooked);

        BookingCreateResult result = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeSeat.SeatId],
            StaffUserId: staffUserId,
            CustomerId: customerId,
            BookingChannel: channel,
            PointsUsed: 0,
            PaymentMethod: paymentMethod,
            CashReceived: 200000m,
            Note: null));

        Assert.False(result.Succeeded);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public void DashboardData_AllThreeRoleDashboards_ReturnConsistentSnapshots()
    {
        AdminDashboardSnapshot admin = DashboardData.LoadAdminDashboard();
        Assert.True(admin.TotalRevenue > 0m);
        Assert.Equal(10, admin.NowShowingCount);
        Assert.Equal(5, admin.ComingSoonCount);
        Assert.Equal(4, admin.TotalRooms);
        Assert.Equal(1, admin.MaintenanceSeats);
        Assert.Equal(12, admin.Showtimes.Count);
        Assert.Equal(8, admin.RecentOrders.Count);

        StaffDashboardSnapshot staff = DashboardData.LoadStaffDashboard(staffId: 2);
        Assert.True(staff.MyTickets > 0);
        Assert.True(staff.MyRevenue > 0m);
        Assert.Equal(18, staff.OpenShowtimesCount);
        Assert.Equal(12, staff.OpenShowtimes.Count);

        CustomerDashboardSnapshot cust = DashboardData.LoadCustomerDashboard(userId: 5, fallbackProfile: null);
        Assert.NotNull(cust.Profile);
        Assert.Equal(1, cust.Profile!.CustomerId);
        Assert.Equal(15, cust.Movies.Count);
        Assert.NotEmpty(cust.MyTickets);
    }

    [Fact]
    public void OrderData_LoadAllOrdersAndTickets_MatchesSeededCountsAndStatusRules()
    {
        List<AdminOrderSummaryRow> orders = OrderData.LoadAllOrders();
        Dictionary<int, IReadOnlyList<OrderTicketDetailRow>> ticketsByOrder = OrderData.LoadAllOrderTickets();

        Assert.Equal(98, orders.Count);
        Assert.Equal(160, ticketsByOrder.Values.Sum(list => list.Count));
        Assert.All(orders, o =>
        {
            Assert.True(o.ActiveTicketsCount <= o.TotalTickets);
            Assert.Equal(o.Status != "Cancelled", o.IsRevenueEffective);
        });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("PBKDF2$100000$not-valid-base64!$bad")]
    [InlineData("PBKDF2$500$AAAA$BBBB")]
    [InlineData("PBKDF2$100000$only_three_parts")]
    public void PasswordHelper_MalformedOrEmptyStoredHash_ReturnsFalseWithoutThrowing(string? badHash)
    {
        bool ok = PasswordHelper.VerifyPassword("AnyPassword@123", badHash, out bool needsUpgrade);

        Assert.False(ok);
        Assert.False(needsUpgrade);
    }

    [Fact]
    public void DashboardData_StaffAndCustomerMetrics_ReflectPartialCancelsClosedRoomsAndAllPendingTickets()
    {
        // 1. Bán 2 vé tại quầy bởi staff1 (#2) cho khách #1 rồi hủy 1 vé -> MyTickets chỉ tăng +1
        StaffDashboardSnapshot staffBefore = DashboardData.LoadStaffDashboard(staffId: 2);
        List<ShowtimeSeatRow> seats = BookingData.LoadShowtimeSeatMap(showtimeId: 7)
            .Where(s => s.IsActive && !s.IsBooked)
            .Take(2)
            .ToList();

        BookingCreateResult order = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: seats.Select(s => s.SeatId).ToList(),
            StaffUserId: 2,
            CustomerId: 1,
            BookingChannel: "Counter",
            PointsUsed: 0,
            PaymentMethod: "Cash",
            CashReceived: 300000m,
            Note: "Test KPI Staff"));
        Assert.True(order.Succeeded);

        CustomerMyTicketRow firstTicket = BookingData.LoadMyTickets(1).First(t => t.OrderId == order.OrderId);
        Assert.True(BookingData.CancelCustomerTicket(firstTicket.TicketId, 1).Succeeded);

        StaffDashboardSnapshot staffAfter = DashboardData.LoadStaffDashboard(staffId: 2);
        Assert.Equal(staffBefore.MyTickets + 1, staffAfter.MyTickets);

        // 2. Tạo thêm 16 vé Booked cho khách #1 -> PendingTicketsCount phải vượt 15 dù MyTickets giới hạn 15 dòng
        List<int> extra16Seats = BookingData.LoadShowtimeSeatMap(showtimeId: 8)
            .Where(s => s.IsActive && !s.IsBooked)
            .Take(16)
            .Select(s => s.SeatId)
            .ToList();
        Assert.True(BookingData.CreateOrder(new BookingCreateInput(8, extra16Seats.Take(8).ToList(), null, 1, "SelfService", 0, "BankTransfer", 0m, null)).Succeeded);
        Assert.True(BookingData.CreateOrder(new BookingCreateInput(8, extra16Seats.Skip(8).ToList(), null, 1, "SelfService", 0, "BankTransfer", 0m, null)).Succeeded);

        CustomerDashboardSnapshot custSnap = DashboardData.LoadCustomerDashboard(userId: 5, fallbackProfile: null);
        Assert.Equal(15, custSnap.MyTickets.Count);
        Assert.Equal(BookingData.LoadMyTickets(1).Count(t => t.CanCancel), custSnap.PendingTicketsCount);
        Assert.True(custSnap.PendingTicketsCount >= 16);

        // Chuyển suất 8 sang Completed -> toàn bộ vé Booked của suất 8 không còn tính vào PendingCheckInCount và PendingTicketsCount
        int staffPendingBeforeComplete = DashboardData.LoadStaffDashboard(staffId: 2).PendingCheckInCount;
        int totalBookedOnShowtime8;
        int cust1BookedOnShowtime8;
        using (SqliteConnection conn = DatabaseHelper.OpenConnection())
        {
            totalBookedOnShowtime8 = conn.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM Tickets t INNER JOIN Orders o ON o.OrderId = t.OrderId WHERE t.ShowtimeId = 8 AND t.Status = 'Booked' AND o.Status != 'Cancelled';");
            cust1BookedOnShowtime8 = conn.ExecuteScalar<int>(
                "SELECT COUNT(*) FROM Tickets t INNER JOIN Orders o ON o.OrderId = t.OrderId WHERE t.ShowtimeId = 8 AND o.CustomerId = 1 AND t.Status = 'Booked' AND o.Status != 'Cancelled';");
            conn.Execute("UPDATE Showtimes SET Status = 'Completed' WHERE ShowtimeId = 8;");
        }

        Assert.True(totalBookedOnShowtime8 >= 16);
        Assert.Equal(staffPendingBeforeComplete - totalBookedOnShowtime8, DashboardData.LoadStaffDashboard(staffId: 2).PendingCheckInCount);
        Assert.Equal(custSnap.PendingTicketsCount - cust1BookedOnShowtime8, DashboardData.LoadCustomerDashboard(userId: 5, fallbackProfile: null).PendingTicketsCount);

        // 3. Đóng Phòng 1 (IsActive = 0) -> StaffDashboard.OpenShowtimes không còn suất của Phòng 1
        using (SqliteConnection conn = DatabaseHelper.OpenConnection())
        {
            conn.Execute("UPDATE Rooms SET IsActive = 0 WHERE RoomId = 1;");
        }

        StaffDashboardSnapshot afterClose = DashboardData.LoadStaffDashboard(staffId: 2);
        Assert.True(afterClose.OpenShowtimesCount < staffAfter.OpenShowtimesCount);
        Assert.DoesNotContain(afterClose.OpenShowtimes, s => s.RoomName == "Phòng 1 - 2D");
    }

    [Fact]
    public void BookingSeatSelectionHelper_ToggleClearAndParsePoints_EnforcesRules()
    {
        List<BookingSeatCellItem> selected = [];
        var maintSeat = new BookingSeatCellItem(new ShowtimeSeatRow { SeatId = 1, SeatCode = "B1", SeatType = "Standard", IsActive = false, IsBooked = false }, 80000m);
        var bookedSeat = new BookingSeatCellItem(new ShowtimeSeatRow { SeatId = 2, SeatCode = "E5", SeatType = "VIP", IsActive = true, IsBooked = true }, 100000m);

        Assert.False(BookingSeatSelectionHelper.ToggleSeat(maintSeat, selected, "không thể chọn", "đã có người đặt", "Tối đa 10 ghế.", out string? maintErr));
        Assert.Contains("B1", maintErr ?? string.Empty);

        Assert.False(BookingSeatSelectionHelper.ToggleSeat(bookedSeat, selected, "không thể chọn", "đã có người đặt", "Tối đa 10 ghế.", out string? bookedErr));
        Assert.Contains("E5", bookedErr ?? string.Empty);

        for (int i = 0; i < BookingData.MaxSeatsPerOrder; i++)
        {
            var seat = new BookingSeatCellItem(new ShowtimeSeatRow { SeatId = 10 + i, SeatCode = $"A{i + 1}", SeatType = "Standard", IsActive = true, IsBooked = false }, 80000m);
            Assert.True(BookingSeatSelectionHelper.ToggleSeat(seat, selected, "không thể chọn", "đã có người đặt", "Tối đa 10 ghế.", out _));
        }

        var eleventh = new BookingSeatCellItem(new ShowtimeSeatRow { SeatId = 99, SeatCode = "C1", SeatType = "Standard", IsActive = true, IsBooked = false }, 80000m);
        Assert.False(BookingSeatSelectionHelper.ToggleSeat(eleventh, selected, "không thể chọn", "đã có người đặt", "Tối đa 10 ghế.", out string? maxErr));
        Assert.Equal("Tối đa 10 ghế.", maxErr);

        // Bỏ chọn 1 ghế rồi xóa toàn bộ
        Assert.True(BookingSeatSelectionHelper.ToggleSeat(selected[0], selected, "không thể chọn", "đã có người đặt", "Tối đa 10 ghế.", out _));
        Assert.Equal(BookingData.MaxSeatsPerOrder - 1, selected.Count);

        BookingSeatSelectionHelper.ClearSelectedSeats(selected);
        Assert.Empty(selected);

        Assert.Equal(0, BookingSeatSelectionHelper.ParseValidPoints("-5", 40));
        Assert.Equal(40, BookingSeatSelectionHelper.ParseValidPoints("999", 40));
        Assert.Equal(25, BookingSeatSelectionHelper.ParseValidPoints(" 25 ", 40));
    }

    [Fact]
    public void AdminOrdersViewModel_PartialAndFullCancel_ComputesMovieRevenueAndCancelledAmountAccurately()
    {
        List<ShowtimeSeatRow> seats = BookingData.LoadShowtimeSeatMap(showtimeId: 7)
            .Where(s => s.IsActive && !s.IsBooked && s.SeatType == "Standard")
            .Take(2)
            .ToList();

        BookingCreateResult order = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: seats.Select(s => s.SeatId).ToList(),
            StaffUserId: null,
            CustomerId: 1,
            BookingChannel: "SelfService",
            PointsUsed: 0,
            PaymentMethod: "BankTransfer",
            CashReceived: 0m,
            Note: "Test doanh thu AdminOrders"));
        Assert.True(order.Succeeded);

        List<CustomerMyTicketRow> tickets = BookingData.LoadMyTickets(1).Where(t => t.OrderId == order.OrderId).ToList();
        Assert.True(BookingData.CancelCustomerTicket(tickets[0].TicketId, 1).Succeeded);

        var vmAfterPartial = new AdminOrdersViewModel { SearchKeyword = order.OrderCode };
        Assert.Single(vmAfterPartial.Orders);
        Assert.Equal(80000m, vmAfterPartial.MovieRevenues.Single().RevenueAmount);
        Assert.Equal("80.000đ", vmAfterPartial.FilteredRevenueText);

        Assert.True(BookingData.CancelCustomerTicket(tickets[1].TicketId, 1).Succeeded);

        var vmAfterFull = new AdminOrdersViewModel { SearchKeyword = order.OrderCode };
        Assert.Equal("0đ", vmAfterFull.FilteredRevenueText);
        Assert.Empty(vmAfterFull.MovieRevenues);
        Assert.Contains("160.000đ", vmAfterFull.CancelledOrdersSubText);
    }

    [Fact]
    public void App_RefreshCurrentMemberProfile_SyncsLatestPointsAndTier()
    {
        AuthResult auth = AuthData.Authenticate("khach1", "Khach@123");
        Assert.True(auth.Succeeded);

        User? previous = App.CurrentUser;
        try
        {
            App.CurrentUser = auth.User;
            using (SqliteConnection conn = DatabaseHelper.OpenConnection())
            {
                conn.Execute("UPDATE Customers SET LoyaltyPoints = 999, Tier = 'Gold' WHERE CustomerId = 1;");
            }

            BookingCustomerSummary? refreshed = App.RefreshCurrentMemberProfile();
            Assert.NotNull(refreshed);
            Assert.Equal(999, refreshed!.LoyaltyPoints);
            Assert.Equal(999, App.CurrentUser!.CustomerProfile!.LoyaltyPoints);
            Assert.Equal(CustomerTier.Gold, App.CurrentUser.CustomerProfile.Tier);
        }
        finally
        {
            App.CurrentUser = previous;
        }
    }

    [Fact]
    public void Helpers_ConnectionPragmasInvariantDateFormatAndCorruptPoster_WorkSafely()
    {
        // 1. DatabaseHelper bật foreign_keys = 1 và busy_timeout = 5000
        using (SqliteConnection conn = DatabaseHelper.OpenConnection())
        {
            Assert.Equal(1, conn.ExecuteScalar<int>("PRAGMA foreign_keys;"));
            Assert.Equal(5000, conn.ExecuteScalar<int>("PRAGMA busy_timeout;"));
        }

        // 2. FormatSqlDateTime giữ nguyên dấu '/' bất kể locale Windows dùng dấu '.' (de-DE)
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            Assert.Equal("01/12/2026", FormatHelper.FormatSqlDateTime("2026-12-01", "dd/MM/yyyy"));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        // 3. PosterHelper.TryLoadPoster trả null an toàn (không crash) trên file ảnh hỏng
        string corruptPath = Path.Combine(Path.GetTempPath(), $"cineverse_corrupt_{Guid.NewGuid():N}.jpg");
        File.WriteAllBytes(corruptPath, [0x00, 0x01, 0x02]);
        try
        {
            RunOnStaThread(() => Assert.Null(PosterHelper.TryLoadPoster(corruptPath)));
        }
        finally
        {
            if (File.Exists(corruptPath)) File.Delete(corruptPath);
        }

        // 4. PosterHelper.SavePosterFile chặn định dạng không phải ảnh
        Assert.Throws<InvalidOperationException>(() => PosterHelper.SavePosterFile("script.exe"));
    }

    [Fact]
    public void DatabaseHelper_RebuildDatabase_CreatesSchemaAndSeededDataWithoutSqliteCli()
    {
        string dbDir = Path.Combine(AppContext.BaseDirectory, "Database");
        string schemaPath = Path.Combine(dbDir, "CinemaManageDB.sql");
        string seedPath = Path.Combine(dbDir, "SeedData.sql");
        string tempDb = Path.Combine(Path.GetTempPath(), $"cineverse_rebuild_{Guid.NewGuid():N}.db");

        try
        {
            // 1. Dựng CSDL trống chỉ có lược đồ 10 bảng
            DatabaseHelper.RebuildDatabase(tempDb, schemaPath, seedSqlPath: null);
            using (var conn = new SqliteConnection($"Data Source={tempDb};Pooling=False"))
            {
                conn.Open();
                int tableCount = conn.ExecuteScalar<int>(
                    "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%';");
                int userCount = conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Users;");
                Assert.Equal(10, tableCount);
                Assert.Equal(0, userCount);
            }

            // 2. Dựng CSDL đầy đủ kèm dữ liệu mẫu
            DatabaseHelper.RebuildDatabase(tempDb, schemaPath, seedPath);
            using (var conn = new SqliteConnection($"Data Source={tempDb};Pooling=False"))
            {
                conn.Open();
                Assert.Equal(29, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Users;"));
                Assert.Equal(25, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Customers;"));
                Assert.Equal(15, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Movies;"));
                Assert.Equal(4, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Rooms;"));
                Assert.Equal(354, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Seats;"));
                Assert.Equal(28, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Showtimes;"));
                Assert.Equal(98, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Orders;"));
                Assert.Equal(160, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Tickets;"));
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(tempDb)) File.Delete(tempDb);
        }
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? captured = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                captured = ex;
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
