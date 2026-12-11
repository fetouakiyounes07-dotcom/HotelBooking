using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Reservations;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Reservations;

/// <summary>Liste des réservations du back-office : tri et pagination en base, réservée aux Admin actifs.</summary>
public sealed class ReservationBackOffice : IReservationBackOffice
{
    public const int MaxPageSize = 100;

    private readonly HotelDbContext _db;

    public ReservationBackOffice(HotelDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResult<ReservationListItemDto>> SearchAsync(
        int staffUserId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var isAdministrator = await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);
        if (!isAdministrator)
        {
            return PagedResult<ReservationListItemDto>.Empty(page, pageSize);
        }

        var query = _db.Reservations.AsNoTracking();
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(r => r.CheckIn)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new ReservationListItemDto(
                r.Id,
                r.Reference,
                r.Customer.FirstName + " " + r.Customer.LastName,
                r.Room.Number,
                r.CheckIn,
                r.CheckOut,
                r.Status,
                r.TotalAmount))
            .ToListAsync(cancellationToken);

        return new PagedResult<ReservationListItemDto>(items, page, pageSize, totalCount);
    }
}
