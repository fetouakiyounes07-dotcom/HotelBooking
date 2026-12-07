using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Availability;
using HotelBooking.Application.Common;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Availability;

/// <summary>
/// Disponibilité calculée en base. Les expressions de chevauchement viennent de ReservationRules :
/// ce service ne fait que les combiner avec le filtre OccupyingStatuses.
/// Utilise le DbContext de la portée : appelé pendant une transaction ouverte sur ce contexte, il lit dans cette transaction.
/// </summary>
public sealed class AvailabilityService : IAvailabilityService
{
    private readonly HotelDbContext _db;

    public AvailabilityService(HotelDbContext db)
    {
        _db = db;
    }

    public async Task<bool> IsRoomAvailableAsync(
        int roomId,
        DateOnly checkIn,
        DateOnly checkOut,
        int? excludeReservationId = null,
        CancellationToken cancellationToken = default)
    {
        if (!ReservationRules.IsValidStay(checkIn, checkOut))
        {
            return false;
        }

        var roomIsActive = await _db.Rooms
            .AnyAsync(r => r.Id == roomId && r.IsActive, cancellationToken);
        if (!roomIsActive)
        {
            return false;
        }

        var reservations = OccupyingReservations(checkIn, checkOut).Where(r => r.RoomId == roomId);
        if (excludeReservationId is { } excludedId)
        {
            reservations = reservations.Where(r => r.Id != excludedId);
        }

        if (await reservations.AnyAsync(cancellationToken))
        {
            return false;
        }

        return !await OverlappingBlocks(checkIn, checkOut)
            .AnyAsync(b => b.RoomId == roomId, cancellationToken);
    }

    public async Task<PagedResult<AvailableRoomDto>> SearchAvailableRoomsAsync(
        AvailabilitySearchQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!ReservationRules.IsValidStay(query.CheckIn, query.CheckOut))
        {
            return PagedResult<AvailableRoomDto>.Empty(Math.Max(1, query.Page), query.PageSize);
        }

        var guests = Math.Max(1, query.Guests);
        var reservedRoomIds = OccupyingReservations(query.CheckIn, query.CheckOut).Select(r => r.RoomId);
        var blockedRoomIds = OverlappingBlocks(query.CheckIn, query.CheckOut).Select(b => b.RoomId);

        var rooms = _db.Rooms.AsNoTracking()
            .Where(r => r.IsActive && r.RoomType.Capacity >= guests)
            .Where(r => !reservedRoomIds.Contains(r.Id) && !blockedRoomIds.Contains(r.Id));

        if (query.RoomTypeId is { } roomTypeId)
        {
            rooms = rooms.Where(r => r.RoomTypeId == roomTypeId);
        }

        return await rooms
            .OrderBy(r => r.RoomType.PricePerNight)
            .ThenBy(r => r.Number)
            .Select(r => new AvailableRoomDto(
                r.Id,
                r.Number,
                r.Floor,
                r.RoomTypeId,
                r.RoomType.Name,
                r.RoomType.Capacity,
                r.RoomType.PricePerNight))
            .ToPagedResultAsync(query.Page, query.PageSize, cancellationToken);
    }

    /// <summary>Réservations occupantes (OccupyingStatuses) qui chevauchent [checkIn, checkOut).</summary>
    private IQueryable<Reservation> OccupyingReservations(DateOnly checkIn, DateOnly checkOut)
        => _db.Reservations
            .Where(ReservationRules.OverlapsStay(checkIn, checkOut))
            .Where(r => ReservationRules.OccupyingStatuses.Contains(r.Status));

    /// <summary>Blocages qui chevauchent [checkIn, checkOut).</summary>
    private IQueryable<RoomBlock> OverlappingBlocks(DateOnly checkIn, DateOnly checkOut)
        => _db.RoomBlocks.Where(ReservationRules.BlockOverlapsStay(checkIn, checkOut));
}
