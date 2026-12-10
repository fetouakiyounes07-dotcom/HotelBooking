using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Restaurant;

/// <summary>
/// Gestion des tables du restaurant, réservée aux comptes Admin actifs (vérifié en base à chaque opération).
/// Une table qui a reçu des réservations ne se supprime pas : elle se désactive.
/// « À venir » = réservations confirmées dont la date est aujourd'hui ou plus tard (date locale de l'hôtel).
/// </summary>
public sealed class RestaurantTableManagement : IRestaurantTableManagement
{
    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;

    public RestaurantTableManagement(HotelDbContext db, TimeProvider timeProvider)
    {
        _db = db;
        _timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<RestaurantTableDto>> GetTablesAsync(
        int staffUserId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return Array.Empty<RestaurantTableDto>();
        }

        var today = _timeProvider.HotelToday();
        return await _db.RestaurantTables.AsNoTracking()
            .OrderBy(t => t.Name)
            .ThenBy(t => t.Id)
            .Select(t => new RestaurantTableDto(
                t.Id,
                t.Name,
                t.Capacity,
                t.IsActive,
                _db.RestaurantBookings.Count(b =>
                    b.RestaurantTableId == t.Id
                    && b.Status == RestaurantBookingStatus.Confirmed
                    && b.Date >= today)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<RestaurantTableBookingDto>> GetUpcomingBookingsAsync(
        int staffUserId, int tableId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return Array.Empty<RestaurantTableBookingDto>();
        }

        var today = _timeProvider.HotelToday();
        return await _db.RestaurantBookings.AsNoTracking()
            .Where(b => b.RestaurantTableId == tableId
                        && b.Status == RestaurantBookingStatus.Confirmed
                        && b.Date >= today)
            .OrderBy(b => b.Date)
            .ThenBy(b => b.StartTime)
            .ThenBy(b => b.Id)
            .Select(b => new RestaurantTableBookingDto(
                b.Id,
                b.Reference,
                b.Date,
                b.StartTime,
                b.PartySize,
                b.Customer.FirstName + " " + b.Customer.LastName))
            .ToListAsync(cancellationToken);
    }

    public async Task<RestaurantTableResult> CreateAsync(
        int staffUserId, RestaurantTableRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NotAuthorized);
        }

        var error = Validate(request);
        if (error is not null)
        {
            return RestaurantTableResult.Failure(error.Value);
        }

        var name = RestaurantRules.NormalizeTableName(request.Name);
        if (await _db.RestaurantTables.AnyAsync(t => t.Name == name, cancellationToken))
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NameAlreadyUsed);
        }

        var table = new RestaurantTable { Name = name, Capacity = request.Capacity, IsActive = true };
        _db.RestaurantTables.Add(table);
        await _db.SaveChangesAsync(cancellationToken);

        return RestaurantTableResult.Success(new RestaurantTableDto(table.Id, table.Name, table.Capacity, true, 0));
    }

    public async Task<RestaurantTableResult> UpdateAsync(
        int staffUserId, int tableId, RestaurantTableRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NotAuthorized);
        }

        var table = await FindAsync(tableId, cancellationToken);
        if (table is null)
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NotFound);
        }

        var error = Validate(request);
        if (error is not null)
        {
            return RestaurantTableResult.Failure(error.Value);
        }

        var name = RestaurantRules.NormalizeTableName(request.Name);
        if (await _db.RestaurantTables.AnyAsync(t => t.Name == name && t.Id != tableId, cancellationToken))
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NameAlreadyUsed);
        }

        // Une capacité réduite ne doit pas laisser une réservation à venir plus grande que la table.
        var today = _timeProvider.HotelToday();
        var capacity = request.Capacity;
        var partyTooLarge = await _db.RestaurantBookings.AnyAsync(b =>
            b.RestaurantTableId == tableId
            && b.Status == RestaurantBookingStatus.Confirmed
            && b.Date >= today
            && b.PartySize > capacity, cancellationToken);
        if (partyTooLarge)
        {
            return RestaurantTableResult.Failure(RestaurantTableError.CapacityBelowUpcomingParty);
        }

        table.Name = name;
        table.Capacity = capacity;
        await _db.SaveChangesAsync(cancellationToken);

        return RestaurantTableResult.Success(await ToDtoAsync(table, today, cancellationToken));
    }

    public async Task<RestaurantTableResult> SetActiveAsync(
        int staffUserId, int tableId, bool isActive, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NotAuthorized);
        }

        var table = await FindAsync(tableId, cancellationToken);
        if (table is null)
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NotFound);
        }

        var today = _timeProvider.HotelToday();
        if (!isActive && await _db.RestaurantBookings.AnyAsync(b =>
                b.RestaurantTableId == tableId
                && b.Status == RestaurantBookingStatus.Confirmed
                && b.Date >= today, cancellationToken))
        {
            return RestaurantTableResult.Failure(RestaurantTableError.HasUpcomingBookings);
        }

        table.IsActive = isActive;
        await _db.SaveChangesAsync(cancellationToken);

        return RestaurantTableResult.Success(await ToDtoAsync(table, today, cancellationToken));
    }

    public async Task<RestaurantTableResult> DeleteAsync(
        int staffUserId, int tableId, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NotAuthorized);
        }

        var table = await FindAsync(tableId, cancellationToken);
        if (table is null)
        {
            return RestaurantTableResult.Failure(RestaurantTableError.NotFound);
        }

        if (await _db.RestaurantBookings.AnyAsync(b => b.RestaurantTableId == tableId, cancellationToken))
        {
            return RestaurantTableResult.Failure(RestaurantTableError.HasBookings);
        }

        _db.RestaurantTables.Remove(table);
        await _db.SaveChangesAsync(cancellationToken);

        return RestaurantTableResult.Success();
    }

    /// <summary>Compte actif, de rôle Admin. Lu en base à chaque opération : un rôle retiré prend effet tout de suite.</summary>
    private Task<bool> IsAdministratorAsync(int staffUserId, CancellationToken cancellationToken)
        => _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);

    private Task<RestaurantTable?> FindAsync(int tableId, CancellationToken cancellationToken)
        => _db.RestaurantTables.SingleOrDefaultAsync(t => t.Id == tableId, cancellationToken);

    private async Task<RestaurantTableDto> ToDtoAsync(RestaurantTable table, DateOnly today, CancellationToken cancellationToken)
    {
        var upcoming = await _db.RestaurantBookings.CountAsync(b =>
            b.RestaurantTableId == table.Id
            && b.Status == RestaurantBookingStatus.Confirmed
            && b.Date >= today, cancellationToken);

        return new RestaurantTableDto(table.Id, table.Name, table.Capacity, table.IsActive, upcoming);
    }

    private static RestaurantTableError? Validate(RestaurantTableRequest request)
    {
        if (!RestaurantRules.IsValidTableName(request.Name))
        {
            return RestaurantTableError.InvalidName;
        }

        if (!RestaurantRules.IsValidTableCapacity(request.Capacity))
        {
            return RestaurantTableError.InvalidCapacity;
        }

        return null;
    }
}
