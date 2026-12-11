using System.Text;
using FluentAssertions;
using HotelBooking.Application.Abstractions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Reservations;
using HotelBooking.Infrastructure.Vouchers;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Bons de réservation PDF et liste du back-office. Chaque test utilise des références de l'année 2041,
/// réservée à cette classe, pour ne pas entrer en collision avec les autres tests de la base partagée.
/// </summary>
public class ReservationVoucherTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static int _nextSequence = 1;

    private readonly SqlServerDatabaseFixture _fixture;

    public ReservationVoucherTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string NextReference() => $"HB-2041-{Interlocked.Increment(ref _nextSequence):0000}";

    private async Task<int> InsertReservationAsync(int customerId, string reference)
    {
        await using var db = _fixture.CreateContext();
        var reservation = new Reservation
        {
            Reference = reference,
            CustomerId = customerId,
            RoomId = SeedIds.Room101,
            CheckIn = new DateOnly(2041, 3, 1),
            CheckOut = new DateOnly(2041, 3, 3),
            Adults = 2,
            Children = 0,
            Status = ReservationStatus.Confirmed,
            NightlyPrice = 110m,
            TotalAmount = 220m,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        return reservation.Id;
    }

    private async Task<int> CreateStaffAsync(UserRole role, bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"voucher-staff-{Guid.NewGuid():N}@example.test",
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

    [Fact]
    public async Task The_owning_customer_gets_a_pdf_named_after_the_reference()
    {
        var reference = NextReference();
        var reservationId = await InsertReservationAsync(SeedIds.Customer1, reference);
        await using var db = _fixture.CreateContext();
        var service = new ReservationVoucherService(db, NullLogger<ReservationVoucherService>.Instance);

        var file = await service.CreateForCustomerAsync(SeedIds.Customer1, reservationId);

        file.Should().NotBeNull();
        file!.FileName.Should().Be($"bon-{reference}.pdf");
        Encoding.ASCII.GetString(file.Content, 0, 4).Should().Be("%PDF");
    }

    [Fact]
    public async Task Another_customer_or_an_unknown_reservation_gets_nothing()
    {
        var reservationId = await InsertReservationAsync(SeedIds.Customer1, NextReference());
        await using var db = _fixture.CreateContext();
        var service = new ReservationVoucherService(db, NullLogger<ReservationVoucherService>.Instance);

        (await service.CreateForCustomerAsync(SeedIds.Customer2, reservationId)).Should().BeNull();
        (await service.CreateForCustomerAsync(SeedIds.Customer1, int.MaxValue)).Should().BeNull();
    }

    [Fact]
    public async Task Only_an_active_administrator_gets_a_voucher_from_the_back_office()
    {
        var reservationId = await InsertReservationAsync(SeedIds.Customer1, NextReference());
        var admin = await CreateStaffAsync(UserRole.Admin);
        var employee = await CreateStaffAsync(UserRole.Employee);
        var deactivatedAdmin = await CreateStaffAsync(UserRole.Admin, isActive: false);
        await using var db = _fixture.CreateContext();
        var service = new ReservationVoucherService(db, NullLogger<ReservationVoucherService>.Instance);

        (await service.CreateForStaffAsync(admin, reservationId)).Should().NotBeNull();
        (await service.CreateForStaffAsync(employee, reservationId)).Should().BeNull();
        (await service.CreateForStaffAsync(deactivatedAdmin, reservationId)).Should().BeNull();
    }

    [Fact]
    public void The_qr_payload_holds_only_the_reference_and_the_dates()
    {
        var payload = VoucherQrPayload.Build("HB-2041-0001", new DateOnly(2041, 3, 1), new DateOnly(2041, 3, 3));

        payload.Should().Be("HOTELBOOKING|HB-2041-0001|2041-03-01|2041-03-03");
        payload.Should().NotContain("@");
    }

    [Fact]
    public async Task Back_office_lists_reservations_for_an_admin_only()
    {
        var reference = NextReference();
        await InsertReservationAsync(SeedIds.Customer1, reference);
        var admin = await CreateStaffAsync(UserRole.Admin);
        var employee = await CreateStaffAsync(UserRole.Employee);
        await using var db = _fixture.CreateContext();
        var service = new ReservationBackOffice(db);

        var page = await service.SearchAsync(admin, 1, 1000);
        page.Items.Should().Contain(r => r.Reference == reference);
        page.PageSize.Should().Be(ReservationBackOffice.MaxPageSize);

        var denied = await service.SearchAsync(employee, 1, 20);
        denied.TotalCount.Should().Be(0);
        denied.Items.Should().BeEmpty();
    }
}
