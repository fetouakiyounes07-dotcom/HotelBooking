using System.Linq.Expressions;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Restaurant;

/// <summary>
/// Disponibilité des tables, calculée en base. Les règles viennent de RestaurantRules (IsValidSlot, IsNotInPast,
/// IsBookableFor, OverlapsSlot, OccupyingStatuses) : ce service ne fait que les combiner.
/// Utilise le DbContext de la portée : appelé pendant une transaction ouverte sur ce contexte, il lit dans cette transaction.
/// </summary>
public sealed class RestaurantAvailabilityService : IRestaurantAvailabilityService
{
    /// <summary>
    /// Filtre des statuts occupants, avec les statuts en constantes : le SQL produit ([Status] = N'Confirmed')
    /// correspond au filtre de l'index unique (RestaurantTableId, Date, StartTime), que SQL Server peut alors
    /// utiliser pour la vérification de chevauchement (verrous de plage resserrés sous Serializable).
    /// Un Contains sur la collection serait paramétré et empêcherait l'usage de l'index filtré.
    /// </summary>
    internal static readonly Expression<Func<RestaurantBooking, bool>> IsOccupying = BuildIsOccupying();

    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;

    public RestaurantAvailabilityService(HotelDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<RestaurantAvailabilityResult> GetAvailableTablesAsync(
        RestaurantAvailabilityQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (!RestaurantRules.IsValidSlot(query.StartTime))
        {
            return RestaurantAvailabilityResult.Failure(RestaurantBookingError.InvalidSlot);
        }

        if (query.PartySize < 1)
        {
            return RestaurantAvailabilityResult.Failure(RestaurantBookingError.InvalidPartySize);
        }

        var (today, now) = _timeProvider.HotelNow();
        if (!RestaurantRules.IsNotInPast(query.Date, query.StartTime, today, now))
        {
            return RestaurantAvailabilityResult.Failure(RestaurantBookingError.SlotInPast);
        }

        var bookable = _db.RestaurantTables.AsNoTracking().Where(RestaurantRules.IsBookableFor(query.PartySize));
        if (!await bookable.AnyAsync(cancellationToken))
        {
            return RestaurantAvailabilityResult.Failure(RestaurantBookingError.NoTableLargeEnough);
        }

        var occupiedTableIds = OccupyingBookings(query.Date, query.StartTime).Select(b => b.RestaurantTableId);

        var tables = await bookable
            .Where(t => !occupiedTableIds.Contains(t.Id))
            .OrderBy(t => t.Capacity)
            .ThenBy(t => t.Name)
            .Select(t => new AvailableTableDto(t.Id, t.Name, t.Capacity))
            .ToListAsync(cancellationToken);

        return RestaurantAvailabilityResult.Success(tables);
    }

    public Task<int?> GetLargestActiveTableCapacityAsync(CancellationToken cancellationToken = default)
        => _db.RestaurantTables.AsNoTracking()
            .Where(RestaurantRules.IsBookableFor(1))
            .MaxAsync(t => (int?)t.Capacity, cancellationToken);

    public async Task<bool> IsTableAvailableAsync(
        int tableId,
        DateOnly date,
        TimeOnly start,
        CancellationToken cancellationToken = default)
    {
        if (!RestaurantRules.IsValidSlot(start))
        {
            return false;
        }

        return !await OccupyingBookings(date, start)
            .AnyAsync(b => b.RestaurantTableId == tableId, cancellationToken);
    }

    /// <summary>Réservations occupantes qui chevauchent le créneau (toutes tables).</summary>
    private IQueryable<RestaurantBooking> OccupyingBookings(DateOnly date, TimeOnly start)
        => _db.RestaurantBookings
            .Where(IsOccupying)
            .Where(RestaurantRules.OverlapsSlot(date, start));

    private static Expression<Func<RestaurantBooking, bool>> BuildIsOccupying()
    {
        var booking = Expression.Parameter(typeof(RestaurantBooking), "b");
        var status = Expression.Property(booking, nameof(RestaurantBooking.Status));

        var body = RestaurantRules.OccupyingStatuses
            .Select(occupying => (Expression)Expression.Equal(status, Expression.Constant(occupying)))
            .Aggregate(Expression.OrElse);

        return Expression.Lambda<Func<RestaurantBooking, bool>>(body, booking);
    }
}
