using FluentAssertions;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Rooms;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Gestion des types de chambre. Chaque test crée ses propres types (les types de départ gardent leurs tarifs
/// pour les autres tests) et utilise des numéros de chambre et de réservation uniques.
/// </summary>
public class RoomTypeManagementTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static int _nextReservationSequence = 1;

    private readonly SqlServerDatabaseFixture _fixture;

    public RoomTypeManagementTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Token() => Guid.NewGuid().ToString("N")[..8];

    private static RoomTypeRequest Request(string name, int capacity = 2, decimal price = 129.50m, string? description = null)
        => new(name, capacity, price, description);

    private RoomTypeManagement CreateService(HotelBooking.Infrastructure.Persistence.HotelDbContext db)
        => new(db, NullLogger<RoomTypeManagement>.Instance);

    private async Task<int> CreateStaffAsync(UserRole role, bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"roomtype-staff-{Guid.NewGuid():N}@example.test",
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
    public async Task Admin_creates_a_room_type_with_trimmed_text_and_its_price()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var name = $"Vue mer {Token()}";
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.CreateAsync(admin, Request(name, 2, 129.50m, "  Balcon face à la mer  "));

        result.Succeeded.Should().BeTrue();
        result.RoomType!.Name.Should().Be(name);
        result.RoomType.PricePerNight.Should().Be(129.50m);
        result.RoomType.Description.Should().Be("Balcon face à la mer");

        var listed = await service.GetRoomTypesAsync(admin);
        listed.Should().Contain(t => t.Name == name && t.PricePerNight == 129.50m && t.RoomCount == 0);
    }

    [Fact]
    public async Task A_duplicate_name_is_refused_even_with_different_spacing()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var name = $"Doublon {Token()}";
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);
        (await service.CreateAsync(admin, Request(name))).Succeeded.Should().BeTrue();

        var result = await service.CreateAsync(admin, Request($"  {name}  "));

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(RoomTypeError.NameAlreadyUsed);
    }

    [Fact]
    public async Task Invalid_values_are_refused_with_the_matching_error()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        (await service.CreateAsync(admin, Request("   "))).Error.Should().Be(RoomTypeError.InvalidName);
        (await service.CreateAsync(admin, Request(Token(), capacity: 0))).Error.Should().Be(RoomTypeError.InvalidCapacity);
        (await service.CreateAsync(admin, Request(Token(), price: 0m))).Error.Should().Be(RoomTypeError.InvalidPrice);
        (await service.CreateAsync(admin, Request(Token(), price: 12.345m))).Error.Should().Be(RoomTypeError.InvalidPrice);
        (await service.CreateAsync(admin, Request(Token(), description: new string('d', 1001))))
            .Error.Should().Be(RoomTypeError.InvalidDescription);
    }

    [Fact]
    public async Task Changing_a_price_keeps_existing_reservations_at_their_frozen_price()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);
        var created = (await service.CreateAsync(admin, Request($"Tarif {Token()}", price: 100m))).RoomType!;

        var room = new Room { Number = "Z" + Token()[..6], Floor = 9, RoomTypeId = created.Id, IsActive = true };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();

        var sequence = Interlocked.Increment(ref _nextReservationSequence);
        var reservation = new Reservation
        {
            Reference = $"HB-2043-{sequence:0000}",
            CustomerId = SeedIds.Customer1,
            RoomId = room.Id,
            CheckIn = new DateOnly(2043, 6, 1),
            CheckOut = new DateOnly(2043, 6, 3),
            Adults = 1,
            Children = 0,
            Status = ReservationStatus.Confirmed,
            NightlyPrice = 100m,
            TotalAmount = 200m,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();

        var updated = await service.UpdateAsync(admin, created.Id, Request(created.Name, price: 150m));

        updated.Succeeded.Should().BeTrue();
        updated.RoomType!.PricePerNight.Should().Be(150m);
        updated.RoomType.RoomCount.Should().Be(1);

        await using var verification = _fixture.CreateContext();
        var stored = await verification.Reservations.AsNoTracking().SingleAsync(r => r.Id == reservation.Id);
        stored.NightlyPrice.Should().Be(100m);
        stored.TotalAmount.Should().Be(200m);
    }

    [Fact]
    public async Task Renaming_to_a_name_used_by_another_type_is_refused()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);
        var first = (await service.CreateAsync(admin, Request($"Premier {Token()}"))).RoomType!;
        var second = (await service.CreateAsync(admin, Request($"Second {Token()}"))).RoomType!;

        var result = await service.UpdateAsync(admin, second.Id, Request(first.Name));

        result.Error.Should().Be(RoomTypeError.NameAlreadyUsed);
    }

    [Fact]
    public async Task Updating_an_unknown_type_reports_not_found()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.UpdateAsync(admin, int.MaxValue, Request(Token()));

        result.Error.Should().Be(RoomTypeError.NotFound);
    }

    [Fact]
    public async Task Employees_and_deactivated_administrators_cannot_read_or_change_room_types()
    {
        var employee = await CreateStaffAsync(UserRole.Employee);
        var deactivatedAdmin = await CreateStaffAsync(UserRole.Admin, isActive: false);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        foreach (var outsider in new[] { employee, deactivatedAdmin })
        {
            (await service.GetRoomTypesAsync(outsider)).Should().BeEmpty();
            (await service.CreateAsync(outsider, Request(Token()))).Error.Should().Be(RoomTypeError.NotAuthorized);
            (await service.UpdateAsync(outsider, SeedIds.RoomTypeSimple, Request("Simple"))).Error
                .Should().Be(RoomTypeError.NotAuthorized);
        }
    }
}
