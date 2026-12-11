using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Alerts;
using HotelBooking.Infrastructure.Persistence;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Alertes du jour et des séjours proches. Horloge fixe au 15/06/2044. Chaque test filtre les alertes sur ses
/// propres réservations, car la base de test contient aussi les données de départ.
/// </summary>
public class OperationalAlertsTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly DateOnly Today = new(2044, 6, 15);

    private readonly SqlServerDatabaseFixture _fixture;

    public OperationalAlertsTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Reference() => "HB-2044-" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();

    private static OperationalAlerts CreateService(HotelDbContext db)
        => new(db, new FixedTimeProvider(2044, 6, 15));

    private async Task<int> CreateStaffAsync(UserRole role, bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"alert-staff-{Guid.NewGuid():N}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = "Martin",
            Role = role,
            IsActive = isActive,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private async Task<int> CreateRoomAsync()
    {
        await using var db = _fixture.CreateContext();
        var room = new Room { Number = "A" + Guid.NewGuid().ToString("N")[..6], Floor = 9, RoomTypeId = SeedIds.RoomTypeSimple, IsActive = true };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return room.Id;
    }

    /// <summary>Séjour de 200 € (deux nuits à 100 €) dans une chambre dédiée au test.</summary>
    private async Task<int> StayAsync(DateOnly checkIn, DateOnly checkOut, ReservationStatus status = ReservationStatus.Confirmed)
    {
        var roomId = await CreateRoomAsync();
        return await _fixture.InsertReservationAsync(Reference(), roomId, checkIn, checkOut, status);
    }

    private async Task PayAsync(int reservationId, decimal amount)
    {
        await using var db = _fixture.CreateContext();
        db.Payments.Add(new Payment { ReservationId = reservationId, Amount = amount, Method = PaymentMethod.Card, PaidAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task An_arrival_today_is_alerted()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await StayAsync(Today, Today.AddDays(2));
        await using var db = _fixture.CreateContext();

        var alerts = await CreateService(db).GetAlertsAsync(admin);

        alerts.Should().ContainSingle(a => a.ReservationId == id && a.Type == AlertType.ArrivalToday);
    }

    [Fact]
    public async Task A_departure_today_is_alerted()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await StayAsync(Today.AddDays(-2), Today);
        await using var db = _fixture.CreateContext();

        var alerts = await CreateService(db).GetAlertsAsync(admin);

        alerts.Should().ContainSingle(a => a.ReservationId == id && a.Type == AlertType.DepartureToday);
    }

    [Fact]
    public async Task An_unpaid_stay_in_the_next_seven_days_is_alerted_with_its_balance()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await StayAsync(Today.AddDays(3), Today.AddDays(5));
        await using var db = _fixture.CreateContext();

        var alerts = await CreateService(db).GetAlertsAsync(admin);

        var alert = alerts.Single(a => a.ReservationId == id && a.Type == AlertType.PaymentPending);
        alert.Balance.Should().Be(200m);
        alert.Severity.Should().Be(HotelBooking.Domain.Enums.AlertSeverity.Warning);
    }

    [Fact]
    public async Task A_stay_in_progress_with_a_balance_is_alerted()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await StayAsync(Today.AddDays(-3), Today.AddDays(1));
        await using var db = _fixture.CreateContext();

        var alerts = await CreateService(db).GetAlertsAsync(admin);

        alerts.Should().ContainSingle(a => a.ReservationId == id && a.Type == AlertType.PaymentPending);
    }

    [Fact]
    public async Task A_stay_far_away_is_not_alerted_for_payment()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await StayAsync(Today.AddDays(30), Today.AddDays(32));
        await using var db = _fixture.CreateContext();

        var alerts = await CreateService(db).GetAlertsAsync(admin);

        alerts.Should().NotContain(a => a.ReservationId == id);
    }

    [Fact]
    public async Task A_fully_paid_stay_is_not_alerted_for_payment()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await StayAsync(Today.AddDays(3), Today.AddDays(5));
        await PayAsync(id, 200m);
        await using var db = _fixture.CreateContext();

        var alerts = await CreateService(db).GetAlertsAsync(admin);

        alerts.Should().NotContain(a => a.ReservationId == id && a.Type == AlertType.PaymentPending);
    }

    [Fact]
    public async Task A_cancelled_arrival_is_not_alerted()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await StayAsync(Today, Today.AddDays(2), ReservationStatus.Cancelled);
        await using var db = _fixture.CreateContext();

        var alerts = await CreateService(db).GetAlertsAsync(admin);

        alerts.Should().NotContain(a => a.ReservationId == id);
    }

    [Fact]
    public async Task Employees_and_deactivated_administrators_get_no_alerts()
    {
        var employee = await CreateStaffAsync(UserRole.Employee);
        var deactivatedAdmin = await CreateStaffAsync(UserRole.Admin, isActive: false);
        await StayAsync(Today, Today.AddDays(2));
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        (await service.GetAlertsAsync(employee)).Should().BeEmpty();
        (await service.GetAlertsAsync(deactivatedAdmin)).Should().BeEmpty();
    }
}
