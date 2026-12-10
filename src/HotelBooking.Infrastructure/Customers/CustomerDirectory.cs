using HotelBooking.Application.Abstractions;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Customers;

public sealed class CustomerDirectory : ICustomerDirectory
{
    private readonly HotelDbContext _db;

    public CustomerDirectory(HotelDbContext db)
    {
        _db = db;
    }

    /// <summary>Customer.UserId est unique (index filtré) : au plus une fiche par compte.</summary>
    public Task<int?> GetCustomerIdByUserIdAsync(int userId, CancellationToken cancellationToken = default)
        => _db.Customers.AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => (int?)c.Id)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<string?> GetPhoneAsync(int customerId, CancellationToken cancellationToken = default)
        => _db.Customers.AsNoTracking()
            .Where(c => c.Id == customerId)
            .Select(c => (string?)c.Phone)
            .SingleOrDefaultAsync(cancellationToken);
}
