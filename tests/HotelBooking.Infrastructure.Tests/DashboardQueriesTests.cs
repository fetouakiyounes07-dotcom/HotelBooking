using FluentAssertions;
using HotelBooking.Application.Dashboard;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Alerts;
using HotelBooking.Infrastructure.Dashboard;
using HotelBooking.Infrastructure.Persistence;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Tableau de bord. Horloge fixe au 15/06/2044 (heure de l'hôtel = UTC). Chaque test compare l'indicateur
/// avant et après ses propres insertions, pour ne dépendre ni des données de seed ni de l'ordre des tests.
/// </summary>
public class DashboardQueriesTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly DateOnly Today = new(2044, 6, 15);

    private readonly SqlServerDatabaseFixture _fixture;

    public DashboardQueriesTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Token() => Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();

    private static string Reference() => "HB-2044-" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();

    private static DashboardQueries CreateService(HotelDbContext db)
    {
        var time = new FixedTimeProvider(2044, 6, 15, 12, 0);
        return new DashboardQueries(db, time, new OperationalAlerts(db, time));
    }

    private async Task<int> InsertUserAsync(UserRole role)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"dash-{Guid.NewGuid():N}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = "Martin",
            Role = role,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private async Task<int> InsertRoomAsync(bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var room = new Room { Number = "D" + Token(), Floor = 9, RoomTypeId = SeedIds.RoomTypeSimple, IsActive = isActive };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return room.Id;
    }

    private async Task<int> InsertStayAsync(
        int roomId, DateOnly checkIn, DateOnly checkOut, decimal total = 200m, DateTime? createdAtUtc = null)
    {
        await using var db = _fixture.CreateContext();
        var nights = checkOut.DayNumber - checkIn.DayNumber;
        var reservation = new Reservation
        {
            Reference = Reference(),
            CustomerId = SeedIds.Customer1,
            RoomId = roomId,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Adults = 1,
            Children = 0,
            Status = ReservationStatus.Confirmed,
            NightlyPrice = total / nights,
            TotalAmount = total,
            CreatedAtUtc = createdAtUtc ?? DateTime.UtcNow
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        return reservation.Id;
    }

    private async Task InsertBlockAsync(int roomId, DateOnly start, DateOnly end)
    {
        await using var db = _fixture.CreateContext();
        db.RoomBlocks.Add(new RoomBlock { RoomId = roomId, StartDate = start, EndDate = end, Reason = "Travaux de test" });
        await db.SaveChangesAsync();
    }

    private async Task PayAsync(int reservationId, decimal amount, DateTime paidAtUtc)
    {
        await using var db = _fixture.CreateContext();
        db.Payments.Add(new Payment
        {
            ReservationId = reservationId,
            Amount = amount,
            Method = PaymentMethod.Cash,
            PaidAt = paidAtUtc
        });
        await db.SaveChangesAsync();
    }

    private async Task<DashboardSummaryDto> SummaryAsync(int adminId)
    {
        await using var db = _fixture.CreateContext();
        var summary = await CreateService(db).GetSummaryAsync(adminId);
        return summary!;
    }

    [Fact]
    public async Task Employees_get_no_dashboard()
    {
        var employee = await InsertUserAsync(UserRole.Employee);
        await using var db = _fixture.CreateContext();

        (await CreateService(db).GetSummaryAsync(employee)).Should().BeNull();
    }

    [Fact]
    public async Task The_summary_covers_seven_days_starting_today()
    {
        var admin = await InsertUserAsync(UserRole.Admin);

        var summary = await SummaryAsync(admin);

        summary.Today.Should().Be(Today);
        summary.NextDays.Should().HaveCount(DashboardQueries.ForecastDays);
        summary.NextDays[0].Date.Should().Be(Today);
        summary.NextDays[^1].Date.Should().Be(Today.AddDays(DashboardQueries.ForecastDays - 1));
    }

    [Fact]
    public async Task Arrivals_departures_and_occupancy_tonight_are_counted()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var before = await SummaryAsync(admin);
        var arrivalRoom = await InsertRoomAsync();
        var departureRoom = await InsertRoomAsync();
        await InsertStayAsync(arrivalRoom, Today, Today.AddDays(2));
        await InsertStayAsync(departureRoom, Today.AddDays(-2), Today);

        var after = await SummaryAsync(admin);

        after.ArrivalsToday.Should().Be(before.ArrivalsToday + 1);
        after.DeparturesToday.Should().Be(before.DeparturesToday + 1);
        after.OccupiedTonight.Should().Be(before.OccupiedTonight + 1, "le départ du jour ne dort pas à l'hôtel");
        after.ActiveRooms.Should().Be(before.ActiveRooms + 2);
    }

    [Fact]
    public async Task A_blocked_room_is_blocked_tonight_and_not_free()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var before = await SummaryAsync(admin);
        var room = await InsertRoomAsync();
        await InsertBlockAsync(room, Today.AddDays(-1), Today.AddDays(1));

        var after = await SummaryAsync(admin);

        after.ActiveRooms.Should().Be(before.ActiveRooms + 1, "la chambre créée est active");
        after.BlockedTonight.Should().Be(before.BlockedTonight + 1);
        after.FreeTonight.Should().Be(before.FreeTonight, "la chambre ajoutée, libre avant le blocage, n'est plus libre ce soir");
    }

    [Fact]
    public async Task Inactive_rooms_are_left_out_of_occupancy()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var before = await SummaryAsync(admin);
        var inactiveRoom = await InsertRoomAsync(isActive: false);
        await InsertStayAsync(inactiveRoom, Today, Today.AddDays(1));

        var after = await SummaryAsync(admin);

        after.ActiveRooms.Should().Be(before.ActiveRooms);
        after.OccupiedTonight.Should().Be(before.OccupiedTonight);
    }

    [Fact]
    public async Task The_open_balance_and_the_amount_collected_today_follow_the_payments()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var before = await SummaryAsync(admin);
        var room = await InsertRoomAsync();
        var stay = await InsertStayAsync(room, Today.AddDays(1), Today.AddDays(3), total: 200m);

        await PayAsync(stay, 50m, new DateTime(2044, 6, 15, 12, 0, 0, DateTimeKind.Utc));
        var after = await SummaryAsync(admin);

        after.OpenBalance.Should().Be(before.OpenBalance + 150m);
        after.CollectedToday.Should().Be(before.CollectedToday + 50m);
    }

    [Fact]
    public async Task Reservations_created_today_are_counted()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var before = await SummaryAsync(admin);
        var room = await InsertRoomAsync();
        await InsertStayAsync(room, Today.AddDays(10), Today.AddDays(11), createdAtUtc: new DateTime(2044, 6, 15, 9, 0, 0, DateTimeKind.Utc));

        var after = await SummaryAsync(admin);

        after.NewReservationsToday.Should().Be(before.NewReservationsToday + 1);
    }
}
