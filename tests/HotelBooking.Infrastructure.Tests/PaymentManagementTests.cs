using FluentAssertions;
using HotelBooking.Application.Payments;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Payments;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Paiements des réservations. Horloge fixe au 15/06/2044 : les séjours de test sont en 2044. Chaque test crée
/// ses propres réservations (100 € la nuit, d'après le helper de fixture) et ses propres références.
/// </summary>
public class PaymentManagementTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly DateOnly Today = new(2044, 6, 15);

    private readonly SqlServerDatabaseFixture _fixture;

    public PaymentManagementTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Reference() => "HB-2044-" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();

    private static PaymentManagement CreateService(HotelDbContext db)
        => new(db, new FixedTimeProvider(2044, 6, 15), NullLogger<PaymentManagement>.Instance);

    private async Task<int> CreateStaffAsync(UserRole role, bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"payment-staff-{Guid.NewGuid():N}@example.test",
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
        var room = new Room { Number = "P" + Guid.NewGuid().ToString("N")[..6], Floor = 9, RoomTypeId = SeedIds.RoomTypeSimple, IsActive = true };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return room.Id;
    }

    /// <summary>Réservation de deux nuits à 100 € : total 200 €.</summary>
    private async Task<int> CreateStayAsync(ReservationStatus status = ReservationStatus.Confirmed, int nights = 2)
    {
        var roomId = await CreateRoomAsync();
        return await _fixture.InsertReservationAsync(
            Reference(), roomId, Today.AddDays(5), Today.AddDays(5 + nights), status);
    }

    [Fact]
    public async Task Admin_sees_open_reservations_with_what_is_paid_and_the_balance()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await CreateStayAsync();
        await using (var seed = _fixture.CreateContext())
        {
            seed.Payments.Add(new Payment { ReservationId = id, Amount = 50m, Method = PaymentMethod.Cash, PaidAt = DateTime.UtcNow });
            await seed.SaveChangesAsync();
        }

        await using var db = _fixture.CreateContext();
        var open = await CreateService(db).GetOpenReservationsAsync(admin);

        var row = open.Single(r => r.Id == id);
        row.TotalAmount.Should().Be(200m);
        row.PaidAmount.Should().Be(50m);
        row.Balance.Should().Be(150m);
    }

    [Fact]
    public async Task Past_departures_and_cancelled_reservations_are_not_listed()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        var past = await _fixture.InsertReservationAsync(Reference(), roomId, new DateOnly(2044, 6, 1), new DateOnly(2044, 6, 3), ReservationStatus.Confirmed);
        var cancelled = await CreateStayAsync(ReservationStatus.Cancelled);
        await using var db = _fixture.CreateContext();

        var open = await CreateService(db).GetOpenReservationsAsync(admin);

        open.Should().NotContain(r => r.Id == past);
        open.Should().NotContain(r => r.Id == cancelled);
    }

    [Fact]
    public async Task A_payment_is_recorded_with_a_trimmed_reference_and_lowers_the_balance()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await CreateStayAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.RecordPaymentAsync(admin, id, new RecordPaymentRequest(100m, PaymentMethod.Card, "  CB-1  "));

        result.Succeeded.Should().BeTrue();
        result.Payment!.Amount.Should().Be(100m);
        var summary = await service.GetReservationPaymentsAsync(admin, id);
        summary!.Balance.Should().Be(100m);
        summary.Payments.Should().ContainSingle(p => p.Reference == "CB-1" && p.Method == PaymentMethod.Card);
    }

    [Fact]
    public async Task A_payment_above_the_balance_is_refused_and_nothing_is_stored()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await CreateStayAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.RecordPaymentAsync(admin, id, new RecordPaymentRequest(200.01m, PaymentMethod.Cash, null));

        result.Error.Should().Be(PaymentError.AmountExceedsBalance);
        (await service.GetReservationPaymentsAsync(admin, id))!.Balance.Should().Be(200m);
    }

    [Fact]
    public async Task Nothing_more_can_be_paid_once_the_balance_is_zero()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await CreateStayAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);
        (await service.RecordPaymentAsync(admin, id, new RecordPaymentRequest(200m, PaymentMethod.Card, null))).Succeeded
            .Should().BeTrue();

        var result = await service.RecordPaymentAsync(admin, id, new RecordPaymentRequest(1m, PaymentMethod.Cash, null));

        result.Error.Should().Be(PaymentError.AmountExceedsBalance);
    }

    [Fact]
    public async Task A_cancelled_reservation_accepts_no_payment()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await CreateStayAsync(ReservationStatus.Cancelled);
        await using var db = _fixture.CreateContext();

        var result = await CreateService(db).RecordPaymentAsync(admin, id, new RecordPaymentRequest(50m, PaymentMethod.Cash, null));

        result.Error.Should().Be(PaymentError.ReservationCancelled);
    }

    [Fact]
    public async Task Invalid_amounts_references_and_unknown_reservations_are_refused()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var id = await CreateStayAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        (await service.RecordPaymentAsync(admin, id, new RecordPaymentRequest(0m, PaymentMethod.Cash, null)))
            .Error.Should().Be(PaymentError.InvalidAmount);
        (await service.RecordPaymentAsync(admin, id, new RecordPaymentRequest(10m, PaymentMethod.Cash, new string('r', 101))))
            .Error.Should().Be(PaymentError.InvalidReference);
        (await service.RecordPaymentAsync(admin, int.MaxValue, new RecordPaymentRequest(10m, PaymentMethod.Cash, null)))
            .Error.Should().Be(PaymentError.NotFound);
        (await service.GetReservationPaymentsAsync(admin, int.MaxValue)).Should().BeNull();
    }

    [Fact]
    public async Task Employees_and_deactivated_administrators_see_and_record_nothing()
    {
        var employee = await CreateStaffAsync(UserRole.Employee);
        var deactivatedAdmin = await CreateStaffAsync(UserRole.Admin, isActive: false);
        var id = await CreateStayAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        foreach (var outsider in new[] { employee, deactivatedAdmin })
        {
            (await service.GetOpenReservationsAsync(outsider)).Should().BeEmpty();
            (await service.GetReservationPaymentsAsync(outsider, id)).Should().BeNull();
            (await service.RecordPaymentAsync(outsider, id, new RecordPaymentRequest(10m, PaymentMethod.Cash, null)))
                .Error.Should().Be(PaymentError.NotAuthorized);
        }
    }
}
