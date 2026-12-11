using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Rooms;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Wpf.Tests;

/// <summary>
/// Chambres et blocages en mémoire, avec les mêmes règles de période, de motif et de fin que le service réel.
/// NextError simule une refus de la base (chevauchement, blocage terminé...). Calls compte les appels reçus.
/// </summary>
public sealed class FakeRoomAvailability : IRoomAvailabilityManagement
{
    private readonly List<RoomAdminDto> _rooms = new();
    private readonly List<RoomBlockDto> _blocks = new();
    private int _nextRoomId = 1;
    private int _nextBlockId = 1;

    public DateOnly Today { get; set; } = new(2044, 1, 1);
    public int Calls { get; private set; }
    public RoomAvailabilityError? NextError { get; set; }
    public Exception? ThrowOnLoad { get; set; }

    public RoomAdminDto AddRoom(string number, bool isActive = true, int upcomingReservations = 0)
    {
        var room = new RoomAdminDto(_nextRoomId++, number, 1, "Simple", isActive, upcomingReservations, 0);
        _rooms.Add(room);
        return room;
    }

    public RoomBlockDto AddBlock(int roomId, DateOnly start, DateOnly end, string reason)
    {
        var block = new RoomBlockDto(_nextBlockId++, roomId, start, end, reason);
        _blocks.Add(block);
        return block;
    }

    public Task<IReadOnlyList<RoomAdminDto>> GetRoomsAsync(int staffUserId, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        IReadOnlyList<RoomAdminDto> list = _rooms
            .OrderBy(r => r.Number)
            .Select(r => r with { UpcomingBlockCount = _blocks.Count(b => b.RoomId == r.Id && b.EndDate > Today) })
            .ToList();
        return Task.FromResult(list);
    }

    public Task<IReadOnlyList<RoomBlockDto>> GetBlocksAsync(int staffUserId, int roomId, CancellationToken cancellationToken = default)
    {
        Calls++;
        IReadOnlyList<RoomBlockDto> list = _blocks
            .Where(b => b.RoomId == roomId && b.EndDate > Today)
            .OrderBy(b => b.StartDate)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<RoomAvailabilityResult> SetActiveAsync(int staffUserId, int roomId, bool isActive, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (NextError is { } error)
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(error));
        }

        var index = _rooms.FindIndex(r => r.Id == roomId);
        if (index < 0)
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(RoomAvailabilityError.NotFound));
        }

        var room = _rooms[index];
        if (!isActive && room.UpcomingReservationCount > 0)
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(RoomAvailabilityError.HasUpcomingReservations));
        }

        _rooms[index] = room with { IsActive = isActive };
        return Task.FromResult(RoomAvailabilityResult.Success());
    }

    public Task<RoomAvailabilityResult> AddBlockAsync(int staffUserId, int roomId, RoomBlockRequest request, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (NextError is { } error)
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(error));
        }

        if (!RoomBlockRules.IsValidPeriod(request.StartDate, request.EndDate))
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(RoomAvailabilityError.InvalidPeriod));
        }

        if (!RoomBlockRules.IsValidReason(request.Reason))
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(RoomAvailabilityError.InvalidReason));
        }

        if (!_rooms.Any(r => r.Id == roomId))
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(RoomAvailabilityError.NotFound));
        }

        if (_blocks.Any(b => b.RoomId == roomId && b.StartDate < request.EndDate && request.StartDate < b.EndDate))
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(RoomAvailabilityError.BlockOverlaps));
        }

        var block = AddBlock(roomId, request.StartDate, request.EndDate, RoomBlockRules.NormalizeReason(request.Reason));
        return Task.FromResult(RoomAvailabilityResult.Success(block));
    }

    public Task<RoomAvailabilityResult> RemoveBlockAsync(int staffUserId, int blockId, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (NextError is { } error)
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(error));
        }

        var block = _blocks.FirstOrDefault(b => b.Id == blockId);
        if (block is null)
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(RoomAvailabilityError.NotFound));
        }

        if (!RoomBlockRules.CanRemove(block.EndDate, Today))
        {
            return Task.FromResult(RoomAvailabilityResult.Failure(RoomAvailabilityError.BlockAlreadyEnded));
        }

        _blocks.Remove(block);
        return Task.FromResult(RoomAvailabilityResult.Success());
    }
}
