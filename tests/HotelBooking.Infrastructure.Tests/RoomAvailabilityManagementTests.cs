using FluentAssertions;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Rooms;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Activation des chambres et blocages. Chaque test crée sa propre chambre et ses propres dates (2044 pour le futur,
/// 2020 pour le passé) : les chambres de départ et les autres tests ne sont pas touchés.
/// </summary>
public class RoomAvailabilityManagementTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public RoomAvailabilityManagementTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Token() => Guid.NewGuid().ToString("N")[..6];

    private static string Reference() => "HB-2044-" + Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();

    private static RoomAvailabilityManagement CreateService(HotelDbContext db)
        => new(db, TimeProvider.System, NullLogger<RoomAvailabilityManagement>.Instance);

    private async Task<int> CreateStaffAsync(UserRole role, bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"availability-staff-{Guid.NewGuid():N}@example.test",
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
        var room = new Room { Number = "Z" + Token(), Floor = 9, RoomTypeId = SeedIds.RoomTypeSimple, IsActive = true };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return room.Id;
    }

    private static RoomBlockRequest Block(DateOnly start, DateOnly end, string reason = "Peinture")
        => new(start, end, reason);

    [Fact]
    public async Task Admin_sees_upcoming_reservation_and_block_counts_per_room()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await _fixture.InsertReservationAsync(Reference(), roomId, new DateOnly(2044, 3, 1), new DateOnly(2044, 3, 3), ReservationStatus.Confirmed);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);
        (await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 4, 1), new DateOnly(2044, 4, 5)))).Succeeded
            .Should().BeTrue();

        var room = (await service.GetRoomsAsync(admin)).Single(r => r.Id == roomId);

        room.UpcomingReservationCount.Should().Be(1);
        room.UpcomingBlockCount.Should().Be(1);
        room.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task A_block_is_added_with_a_trimmed_reason_and_listed()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 5, 1), new DateOnly(2044, 5, 3), "  Peinture  "));

        result.Succeeded.Should().BeTrue();
        result.Block!.Reason.Should().Be("Peinture");
        var listed = await service.GetBlocksAsync(admin, roomId);
        listed.Should().ContainSingle(b => b.Id == result.Block.Id && b.StartDate == new DateOnly(2044, 5, 1));
    }

    [Fact]
    public async Task A_block_over_a_confirmed_reservation_is_refused()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await _fixture.InsertReservationAsync(Reference(), roomId, new DateOnly(2044, 6, 10), new DateOnly(2044, 6, 12), ReservationStatus.Confirmed);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 6, 11), new DateOnly(2044, 6, 13)));

        result.Error.Should().Be(RoomAvailabilityError.ReservationsOverlap);
    }

    [Fact]
    public async Task A_cancelled_reservation_does_not_prevent_a_block()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await _fixture.InsertReservationAsync(Reference(), roomId, new DateOnly(2044, 7, 1), new DateOnly(2044, 7, 3), ReservationStatus.Cancelled);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 7, 1), new DateOnly(2044, 7, 3)));

        result.Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task A_block_overlapping_another_block_is_refused()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);
        (await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 8, 1), new DateOnly(2044, 8, 5)))).Succeeded
            .Should().BeTrue();

        var result = await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 8, 3), new DateOnly(2044, 8, 7)));

        result.Error.Should().Be(RoomAvailabilityError.BlockOverlaps);
    }

    [Fact]
    public async Task An_empty_period_or_an_empty_reason_is_refused()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        (await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 9, 1), new DateOnly(2044, 9, 1))))
            .Error.Should().Be(RoomAvailabilityError.InvalidPeriod);
        (await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 9, 1), new DateOnly(2044, 9, 2), "   ")))
            .Error.Should().Be(RoomAvailabilityError.InvalidReason);
    }

    [Fact]
    public async Task A_block_on_an_unknown_room_reports_not_found()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.AddBlockAsync(admin, int.MaxValue, Block(new DateOnly(2044, 9, 1), new DateOnly(2044, 9, 2)));

        result.Error.Should().Be(RoomAvailabilityError.NotFound);
    }

    [Fact]
    public async Task A_room_with_upcoming_reservations_cannot_be_deactivated()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await _fixture.InsertReservationAsync(Reference(), roomId, new DateOnly(2044, 10, 1), new DateOnly(2044, 10, 3), ReservationStatus.Confirmed);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.SetActiveAsync(admin, roomId, false);

        result.Error.Should().Be(RoomAvailabilityError.HasUpcomingReservations);
        (await db.Rooms.AsNoTracking().SingleAsync(r => r.Id == roomId)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task A_room_without_upcoming_reservations_can_be_deactivated_and_reactivated()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        (await service.SetActiveAsync(admin, roomId, false)).Succeeded.Should().BeTrue();
        (await db.Rooms.AsNoTracking().SingleAsync(r => r.Id == roomId)).IsActive.Should().BeFalse();

        (await service.SetActiveAsync(admin, roomId, true)).Succeeded.Should().BeTrue();
        (await db.Rooms.AsNoTracking().SingleAsync(r => r.Id == roomId)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task An_upcoming_block_can_be_removed_and_then_no_longer_exists()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);
        var block = (await service.AddBlockAsync(admin, roomId, Block(new DateOnly(2044, 11, 1), new DateOnly(2044, 11, 4)))).Block!;

        (await service.RemoveBlockAsync(admin, block.Id)).Succeeded.Should().BeTrue();

        (await service.GetBlocksAsync(admin, roomId)).Should().BeEmpty();
        (await service.RemoveBlockAsync(admin, block.Id)).Error.Should().Be(RoomAvailabilityError.NotFound);
    }

    [Fact]
    public async Task A_block_that_has_ended_stays_in_the_history()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        var roomId = await CreateRoomAsync();
        int blockId;
        await using (var seed = _fixture.CreateContext())
        {
            var past = new RoomBlock
            {
                RoomId = roomId,
                StartDate = new DateOnly(2020, 1, 1),
                EndDate = new DateOnly(2020, 1, 5),
                Reason = "Ancienne rénovation"
            };
            seed.RoomBlocks.Add(past);
            await seed.SaveChangesAsync();
            blockId = past.Id;
        }

        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        (await service.RemoveBlockAsync(admin, blockId)).Error.Should().Be(RoomAvailabilityError.BlockAlreadyEnded);
        (await service.GetBlocksAsync(admin, roomId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Employees_and_deactivated_administrators_cannot_manage_availability()
    {
        var employee = await CreateStaffAsync(UserRole.Employee);
        var deactivatedAdmin = await CreateStaffAsync(UserRole.Admin, isActive: false);
        var roomId = await CreateRoomAsync();
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        foreach (var outsider in new[] { employee, deactivatedAdmin })
        {
            (await service.GetRoomsAsync(outsider)).Should().BeEmpty();
            (await service.GetBlocksAsync(outsider, roomId)).Should().BeEmpty();
            (await service.SetActiveAsync(outsider, roomId, false)).Error.Should().Be(RoomAvailabilityError.NotAuthorized);
            (await service.AddBlockAsync(outsider, roomId, Block(new DateOnly(2044, 12, 1), new DateOnly(2044, 12, 3))))
                .Error.Should().Be(RoomAvailabilityError.NotAuthorized);
            (await service.RemoveBlockAsync(outsider, 1)).Error.Should().Be(RoomAvailabilityError.NotAuthorized);
        }
    }
}
