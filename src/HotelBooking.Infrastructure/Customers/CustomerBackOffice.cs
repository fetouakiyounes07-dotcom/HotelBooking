using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Customers;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Customers;

/// <summary>Lecture des clients pour le back-office : filtrage, tri et pagination en base.</summary>
public sealed class CustomerBackOffice : ICustomerBackOffice
{
    public const int MaxSearchLength = 100;
    public const int MaxPageSize = 100;

    private readonly HotelDbContext _db;

    public CustomerBackOffice(HotelDbContext db)
    {
        _db = db;
    }

    public async Task<PagedResult<CustomerSummaryDto>> SearchAsync(
        int staffUserId, string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var isAdministrator = await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);
        if (!isAdministrator)
        {
            return PagedResult<CustomerSummaryDto>.Empty(page, pageSize);
        }

        var query = _db.Customers.AsNoTracking().AsQueryable();
        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var needle = term.Length > MaxSearchLength ? term[..MaxSearchLength] : term;

            query = query.Where(c =>
                c.FirstName.Contains(needle) || c.LastName.Contains(needle) || c.Email.Contains(needle));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(c => c.LastName)
            .ThenBy(c => c.FirstName)
            .ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CustomerSummaryDto(
                c.Id,
                c.FirstName,
                c.LastName,
                c.Email,
                c.Phone,
                c.Country,
                c.CreatedAtUtc,
                c.Reservations.Count))
            .ToListAsync(cancellationToken);

        return new PagedResult<CustomerSummaryDto>(items, page, pageSize, totalCount);
    }
}
