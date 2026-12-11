using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Customers;

namespace HotelBooking.Wpf.Tests;

/// <summary>Clients en mémoire, recherchés et paginés comme en base (sans distinction de casse).</summary>
public sealed class FakeCustomers : ICustomerBackOffice
{
    private readonly List<CustomerSummaryDto> _customers = new();
    private int _nextId = 1;

    public Exception? ThrowOnLoad { get; set; }

    public CustomerSummaryDto Add(
        string firstName, string lastName, string email, string phone = "0600000000", string? country = "Maroc", int reservations = 0)
    {
        var customer = new CustomerSummaryDto(
            _nextId++, firstName, lastName, email, phone, country, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), reservations);
        _customers.Add(customer);
        return customer;
    }

    public Task<PagedResult<CustomerSummaryDto>> SearchAsync(
        int staffUserId, string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        var term = search?.Trim() ?? string.Empty;
        var matches = _customers
            .Where(c => term.Length == 0
                        || c.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || c.LastName.Contains(term, StringComparison.OrdinalIgnoreCase)
                        || c.Email.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(c => c.LastName, StringComparer.Ordinal)
            .ThenBy(c => c.FirstName, StringComparer.Ordinal)
            .ThenBy(c => c.Id)
            .ToList();

        var items = matches.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedResult<CustomerSummaryDto>(items, page, pageSize, matches.Count));
    }
}
