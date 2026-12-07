using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Rooms;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Rooms;

/// <summary>Catalogue lu en base, sans suivi des entités, projeté directement vers les DTO.</summary>
public sealed class RoomCatalog : IRoomCatalog
{
    private readonly HotelDbContext _db;

    public RoomCatalog(HotelDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<RoomTypeDto>> GetRoomTypesAsync(CancellationToken cancellationToken = default)
        => await _db.RoomTypes.AsNoTracking()
            .OrderBy(t => t.PricePerNight)
            .ThenBy(t => t.Name)
            .Select(t => new RoomTypeDto(t.Id, t.Name, t.Capacity, t.PricePerNight))
            .ToListAsync(cancellationToken);

    public Task<RoomSummaryDto?> GetRoomSummaryAsync(int roomId, CancellationToken cancellationToken = default)
        => _db.Rooms.AsNoTracking()
            .Where(r => r.Id == roomId)
            .Select(r => new RoomSummaryDto(
                r.Id,
                r.Number,
                r.Floor,
                r.RoomTypeId,
                r.RoomType.Name,
                r.RoomType.Description,
                r.RoomType.Capacity,
                r.RoomType.PricePerNight,
                r.IsActive))
            .SingleOrDefaultAsync(cancellationToken);
}
