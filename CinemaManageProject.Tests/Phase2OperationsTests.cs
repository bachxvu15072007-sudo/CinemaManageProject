using System.Globalization;
using System.IO;
using System.Windows.Media;
using CinemaManageProject.Data;
using CinemaManageProject.Helpers;
using CinemaManageProject.Models;
using CinemaManageProject.ViewModels;
using CinemaManageProject.ViewModels.Admin;
using CinemaManageProject.ViewModels.Customer;
using Dapper;
using Microsoft.Data.Sqlite;
using Xunit;

namespace CinemaManageProject.Tests;

[Collection("CinemaDatabase")]
public sealed class Phase2OperationsTests
{
    private readonly CinemaDatabaseFixture _db;

    public Phase2OperationsTests(CinemaDatabaseFixture db)
    {
        _db = db;
        _db.ResetDatabase();
    }

    [Fact]
    public void Profile_UpdateOwnProfile_SyncsUsersAndCustomers_AndValidatesInput()
    {
        AuthResult auth = AuthData.Authenticate("khach1", "Khach@123");
        Assert.True(auth.Succeeded);
        int userId = auth.User!.UserId;

        // Invalid empty name
        UserActionResult badName = UserData.UpdateOwnProfile(new OwnProfileUpdateInput(userId, "   ", "a@b.com", "0901000001", null));
        Assert.False(badName.Succeeded);

        // Invalid email
        UserActionResult badEmail = UserData.UpdateOwnProfile(new OwnProfileUpdateInput(userId, "Nguyễn Văn Test", "not-an-email", "0901000001", null));
        Assert.False(badEmail.Succeeded);

        // Duplicate phone belonging to another customer
        UserActionResult dupPhone = UserData.UpdateOwnProfile(new OwnProfileUpdateInput(userId, "Nguyễn Văn Test", "khach1@test.vn", "0901000002", null));
        Assert.False(dupPhone.Succeeded);

        // Valid update syncs both Users and Customers
        UserActionResult ok = UserData.UpdateOwnProfile(new OwnProfileUpdateInput(userId, "Nguyễn Văn Mới", "moi@cineverse.vn", "0901000001", "1999-05-12"));
        Assert.True(ok.Succeeded);

        UserProfileSnapshot? snapshot = UserData.LoadOwnProfile(userId);
        Assert.NotNull(snapshot);
        Assert.Equal("Nguyễn Văn Mới", snapshot!.FullName);
        Assert.Equal("moi@cineverse.vn", snapshot.Email);
        Assert.Equal("1999-05-12", snapshot.DateOfBirthSql);
        Assert.True(snapshot.IsCustomerRole);

        BookingCustomerSummary? customer = BookingData.FindCustomerByUserId(userId);
        Assert.NotNull(customer);
        Assert.Equal("Nguyễn Văn Mới", customer!.FullName);
        Assert.Equal("moi@cineverse.vn", customer.Email);
        Assert.Equal("1999-05-12", customer.DateOfBirthSql);
    }

    [Fact]
    public void Profile_ChangeOwnPassword_VerifiesCurrentPassword_AndHashesNewPassword()
    {
        AuthResult auth = AuthData.Authenticate("staff1", "Staff@123");
        Assert.True(auth.Succeeded);
        int userId = auth.User!.UserId;

        Assert.False(UserData.ChangeOwnPassword(userId, "Wrong@123", "NewPass@123").Succeeded);
        Assert.False(UserData.ChangeOwnPassword(userId, "Staff@123", "123").Succeeded);
        Assert.False(UserData.ChangeOwnPassword(userId, "Staff@123", "Staff@123").Succeeded);

        UserActionResult changed = UserData.ChangeOwnPassword(userId, "Staff@123", "StaffNew@999");
        Assert.True(changed.Succeeded);

        Assert.False(AuthData.Authenticate("staff1", "Staff@123").Succeeded);
        Assert.True(AuthData.Authenticate("staff1", "StaffNew@999").Succeeded);

        using SqliteConnection conn = DatabaseHelper.OpenConnection();
        string stored = conn.ExecuteScalar<string>("SELECT Password FROM Users WHERE UserId = @id;", new { id = userId })!;
        Assert.StartsWith("PBKDF2$", stored, StringComparison.Ordinal);
    }

    [Fact]
    public void CheckIn_TrySwapTicketSeat_SwapsSameTierSeat_AndBlocksDifferentTierOrBookedSeat()
    {
        List<ShowtimeSeatRow> map = BookingData.LoadShowtimeSeatMap(showtimeId: 7);
        List<ShowtimeSeatRow> freeStandard = map.Where(s => s.IsActive && !s.IsBooked && s.SeatType == nameof(SeatType.Standard)).Take(2).ToList();
        ShowtimeSeatRow? freeVip = map.FirstOrDefault(s => s.IsActive && !s.IsBooked && s.SeatType == nameof(SeatType.VIP));
        Assert.Equal(2, freeStandard.Count);
        Assert.NotNull(freeVip);

        BookingCreateResult order = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeStandard[0].SeatId],
            StaffUserId: 2,
            CustomerId: null,
            BookingChannel: nameof(BookingChannel.Counter),
            PointsUsed: 0,
            PaymentMethod: nameof(PaymentMethod.Cash),
            CashReceived: 200000m,
            Note: "Test Swap"));
        Assert.True(order.Succeeded);

        CheckInTicketRow? ticket = CheckInData.LookupTicketByCode(order.TicketCodes[0]);
        Assert.NotNull(ticket);

        // Block different tier
        CheckInActionResult diffTier = CheckInData.TrySwapTicketSeat(ticket!.TicketId, freeVip!.SeatId, staffUserId: 2);
        Assert.False(diffTier.Succeeded);

        // Block same seat
        CheckInActionResult sameSeat = CheckInData.TrySwapTicketSeat(ticket.TicketId, ticket.SeatId, staffUserId: 2);
        Assert.False(sameSeat.Succeeded);

        // Allow same tier free seat
        CheckInActionResult swapped = CheckInData.TrySwapTicketSeat(ticket.TicketId, freeStandard[1].SeatId, staffUserId: 2);
        Assert.True(swapped.Succeeded);
        Assert.NotNull(swapped.UpdatedTicket);
        Assert.Equal(freeStandard[1].SeatCode, swapped.UpdatedTicket!.SeatCode);
    }

    [Fact]
    public void Booking_CancelTicketByStaff_SupportsWalkInAndMemberRefunds()
    {
        List<ShowtimeSeatRow> freeSeats = BookingData.LoadShowtimeSeatMap(showtimeId: 7)
            .Where(s => s.IsActive && !s.IsBooked)
            .Take(2)
            .ToList();
        Assert.Equal(2, freeSeats.Count);

        // 1. Walk-in counter ticket (CustomerId = null)
        BookingCreateResult walkIn = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeSeats[0].SeatId],
            StaffUserId: 2,
            CustomerId: null,
            BookingChannel: nameof(BookingChannel.Counter),
            PointsUsed: 0,
            PaymentMethod: nameof(PaymentMethod.Cash),
            CashReceived: 300000m,
            Note: "Walk-in"));
        Assert.True(walkIn.Succeeded);
        CheckInTicketRow walkInTicket = CheckInData.LookupTicketByCode(walkIn.TicketCodes[0])!;
        CancelTicketResult cancelWalkIn = BookingData.CancelTicketByStaff(walkInTicket.TicketId, staffUserId: 2);
        Assert.True(cancelWalkIn.Succeeded);
        Assert.Equal(nameof(OrderStatus.Cancelled), cancelWalkIn.NewOrderStatus);
        Assert.Equal(walkIn.TotalAmount, cancelWalkIn.RefundedAmount);

        // 2. Member counter ticket (CustomerId = 1)
        BookingCustomerSummary beforeCust = BookingData.FindCustomerById(1)!;
        BookingCreateResult memberOrder = BookingData.CreateOrder(new BookingCreateInput(
            ShowtimeId: 7,
            SeatIds: [freeSeats[1].SeatId],
            StaffUserId: 2,
            CustomerId: 1,
            BookingChannel: nameof(BookingChannel.Counter),
            PointsUsed: 0,
            PaymentMethod: nameof(PaymentMethod.Cash),
            CashReceived: 300000m,
            Note: "Member"));
        Assert.True(memberOrder.Succeeded);
        CheckInTicketRow memberTicket = CheckInData.LookupTicketByCode(memberOrder.TicketCodes[0])!;
        CancelTicketResult cancelMember = BookingData.CancelTicketByStaff(memberTicket.TicketId, staffUserId: 2);
        Assert.True(cancelMember.Succeeded);
        Assert.Equal(beforeCust.LoyaltyPoints, cancelMember.UpdatedPoints);
    }

    [Fact]
    public void Room_TrySetRoomActive_BlocksRoomWithUpcomingShowtimes_AndAllowsEmptyRoom()
    {
        // Room 1 has OpenForSale/Scheduled showtimes in seed data -> must block closing
        SeatToggleResult blocked = RoomData.TrySetRoomActive(roomId: 1, isActive: false);
        Assert.False(blocked.Succeeded);

        // Cancel all upcoming showtimes in Room 4 temporarily to test close + reopen
        using (SqliteConnection conn = DatabaseHelper.OpenConnection())
        {
            conn.Execute("UPDATE Showtimes SET Status = 'Cancelled' WHERE RoomId = 4 AND Status IN ('OpenForSale', 'Scheduled');");
        }

        SeatToggleResult closed = RoomData.TrySetRoomActive(roomId: 4, isActive: false);
        Assert.True(closed.Succeeded);

        SeatToggleResult reopened = RoomData.TrySetRoomActive(roomId: 4, isActive: true);
        Assert.True(reopened.Succeeded);
    }

    [Fact]
    public void AdminShowtimes_CustomBasePriceAndWeeklyGrid_WorksCorrectly()
    {
        var vm = new AdminShowtimesViewModel();
        Assert.Equal(7, vm.WeeklyDayHeaders.Count);
        Assert.Equal(4, vm.WeeklyRoomRows.Count);
        Assert.True(vm.IsListView);

        vm.SetViewMode(true);
        Assert.True(vm.IsWeeklyView);
        DateOnly initialMonday = vm.WeekStartDate;
        vm.NextWeek();
        Assert.Equal(initialMonday.AddDays(7), vm.WeekStartDate);
        vm.PreviousWeek();
        Assert.Equal(initialMonday, vm.WeekStartDate);

        // Custom base price creation on a far future date to avoid conflicts
        DateOnly farDate = DateOnly.FromDateTime(DateTime.Today.AddDays(45));
        vm.StartNewShowtimeForSlot(roomId: 1, date: farDate);
        vm.StartTimeText = "10:00";
        vm.BaseTicketPriceText = "95000";
        vm.SaveShowtime();
        Assert.False(vm.HasError, vm.ErrorMessage);
        Assert.NotNull(vm.SelectedShowtime);
        Assert.Equal(95000m, vm.SelectedShowtime!.BaseTicketPrice);
    }

    [Fact]
    public void CustomerDashboard_ComputeTierProgress_HandlesAllFourTiers()
    {
        (string t0, double r0) = CustomerDashboardViewModel.ComputeTierProgress(250_000m);
        Assert.Contains("Silver", t0, StringComparison.Ordinal);
        Assert.Equal(0.25, r0, precision: 2);

        (string t1, double r1) = CustomerDashboardViewModel.ComputeTierProgress(3_000_000m);
        Assert.Contains("Gold", t1, StringComparison.Ordinal);
        Assert.Equal(0.5, r1, precision: 2);

        (string t2, double r2) = CustomerDashboardViewModel.ComputeTierProgress(7_500_000m);
        Assert.Contains("Platinum", t2, StringComparison.Ordinal);
        Assert.Equal(0.5, r2, precision: 2);

        (string t3, double r3) = CustomerDashboardViewModel.ComputeTierProgress(12_000_000m);
        Assert.Contains("Platinum", t3, StringComparison.Ordinal);
        Assert.Equal(1.0, r3, precision: 2);
    }

    [Fact]
    public void CustomerBrowse_ConfirmBooking_BuildsLastBookingReceiptData()
    {
        AuthResult auth = AuthData.Authenticate("khach1", "Khach@123");
        Assert.True(auth.Succeeded);

        PrintableReceiptData? receipt = null;
        string? err = null;

        RunOnStaThread(() =>
        {
            User? previous = App.CurrentUser;
            try
            {
                App.CurrentUser = auth.User;
                var vm = new CustomerBrowseViewModel();
                OpenShowtimeOption? open = BookingData.LoadOpenShowtimes().FirstOrDefault(s => s.AvailableSeatsCount > 0);
                Assert.NotNull(open);

                BrowseMovieCardItem? movieCard = vm.Movies.FirstOrDefault(m => m.MovieId == open!.MovieId);
                if (movieCard is null)
                {
                    vm.SetStatusFilter("All");
                    movieCard = vm.Movies.First(m => m.MovieId == open!.MovieId);
                }

                vm.SelectMovie(movieCard);
                vm.SelectedShowtime = vm.MovieShowtimes.First(s => s.ShowtimeId == open!.ShowtimeId);
                BookingSeatCellItem? seat = vm.SeatRows.SelectMany(r => r.Seats).FirstOrDefault(s => s.IsActive && !s.IsBooked);
                Assert.NotNull(seat);
                vm.ToggleSeat(seat);
                vm.ConfirmBooking();
                err = vm.ErrorMessage;
                receipt = vm.LastBookingReceiptData;
            }
            finally
            {
                App.CurrentUser = previous;
            }
        });

        Assert.Null(err);
        Assert.NotNull(receipt);
        Assert.Single(receipt!.Tickets);
        Assert.False(string.IsNullOrWhiteSpace(receipt.OrderCode));
    }

    [Fact]
    public void LoginViewModel_FiveThemePillsAndFeaturedPosters_WorkCorrectly()
    {
        CinemaThemeId originalTheme = ThemeHelper.Palette.CurrentThemeId;
        RunOnStaThread(() =>
        {
            try
            {
                var vm = new LoginViewModel();
                vm.SelectTheme(CinemaThemeId.Spring);
                Assert.Equal("Active", vm.SpringTag);
                Assert.Equal("Inactive", vm.OriginalTag);

                vm.SelectTheme(CinemaThemeId.Winter);
                Assert.Equal("Active", vm.WinterTag);
                Assert.Equal("Inactive", vm.SpringTag);

                vm.TogglePasswordVisibility();
                Assert.True(vm.IsPasswordVisible);
                Assert.False(vm.IsPasswordHidden);

                vm.SetMode(true);
                Assert.True(vm.IsRegisterMode);
                Assert.Equal("Active", vm.RegisterTabTag);
                Assert.Equal("Inactive", vm.LoginTabTag);
            }
            finally
            {
                ThemeHelper.ApplyTheme(originalTheme, savePreference: false);
            }
        });
    }

    [Fact]
    public void DatabaseHelper_EmbeddedResources_RebuildWorkingDatabaseWithoutExternalFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"cineverse_embed_{Guid.NewGuid():N}");
        string tempDb = Path.Combine(tempDir, "cinema.db");
        try
        {
            bool ok = DatabaseHelper.TryRebuildFromEmbeddedResources(tempDb);
            Assert.True(ok);
            Assert.True(File.Exists(tempDb));

            using var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = tempDb, Pooling = false }.ToString());
            conn.Open();
            Assert.Equal(1, conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Users WHERE Username = 'admin';"));
            Assert.True(conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Movies;") > 0);
            Assert.True(conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Showtimes;") > 0);
            Assert.True(conn.ExecuteScalar<int>("SELECT COUNT(*) FROM Orders;") > 0);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public void DatabaseHelper_ResolvePath_FallsBackToLocalAppDataWhenDatabaseMissingOrInsideZipTemp()
    {
        string fakeFallback = Path.Combine(Path.GetTempPath(), "cineverse_fallback", "cinema.db");

        // 1. Giả lập Windows Explorer chạy trực tiếp .exe trong file .zip
        string zipTempDir = Path.Combine(Path.GetTempPath(), "abc123_CineverseCinema-win-x64-v1.1.0.zip.123");
        Assert.Equal(fakeFallback, DatabaseHelper.ResolveDatabaseFilePathForDirectory(zipTempDir, fakeFallback));

        // 2. Thư mục trống không có Database\
        string emptyDir = Path.Combine(Path.GetTempPath(), $"cineverse_empty_{Guid.NewGuid():N}");
        Directory.CreateDirectory(emptyDir);
        try
        {
            Assert.Equal(fakeFallback, DatabaseHelper.ResolveDatabaseFilePathForDirectory(emptyDir, fakeFallback));
        }
        finally
        {
            Directory.Delete(emptyDir, recursive: true);
        }

        // 3. Thư mục chạy test đầy đủ có Database\cinema.db và ghi được -> giữ đường dẫn cục bộ
        string expectedLocal = Path.Combine(Path.GetFullPath(AppContext.BaseDirectory), "Database", "cinema.db");
        Assert.Equal(expectedLocal, DatabaseHelper.ResolveDatabaseFilePathForDirectory(AppContext.BaseDirectory, fakeFallback));
    }

    [Fact]
    public void PosterHelper_TryLoadEmbeddedPoster_LoadsBundledMoviePoster()
    {
        ImageSource? image = null;
        RunOnStaThread(() => image = PosterHelper.TryLoadEmbeddedPoster("Posters/mai.jpg"));
        Assert.NotNull(image);
        Assert.True(image!.IsFrozen);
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
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(captured).Throw();
        }
    }
}
