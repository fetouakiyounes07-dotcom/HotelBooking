using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Customers;

namespace HotelBooking.Infrastructure.Tests;

public class CustomerDirectoryTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public CustomerDirectoryTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<int?> GetCustomerIdAsync(int userId)
    {
        await using var db = _fixture.CreateContext();
        return await new CustomerDirectory(db).GetCustomerIdByUserIdAsync(userId);
    }

    private async Task<User> InsertUserAsync(UserRole role, bool withCustomerProfile)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"user-{Guid.NewGuid():N}@example.test",
            PasswordHash = "not-a-real-hash",
            FirstName = "Test",
            LastName = "Utilisateur",
            Role = role,
            CreatedAtUtc = DateTime.UtcNow
        };

        if (withCustomerProfile)
        {
            user.CustomerProfile = new Customer
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                Phone = "+33 6 00 00 00 00",
                CreatedAtUtc = DateTime.UtcNow
            };
        }

        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task Returns_the_customer_linked_to_the_account()
    {
        var user = await InsertUserAsync(UserRole.Customer, withCustomerProfile: true);

        var customerId = await GetCustomerIdAsync(user.Id);

        customerId.Should().Be(user.CustomerProfile!.Id);
    }

    [Fact]
    public async Task Returns_null_for_an_account_without_customer_profile()
    {
        var admin = await InsertUserAsync(UserRole.Admin, withCustomerProfile: false);

        var customerId = await GetCustomerIdAsync(admin.Id);

        customerId.Should().BeNull();
    }

    [Fact]
    public async Task Returns_null_for_an_unknown_account()
    {
        var customerId = await GetCustomerIdAsync(99999);

        customerId.Should().BeNull();
    }
}
