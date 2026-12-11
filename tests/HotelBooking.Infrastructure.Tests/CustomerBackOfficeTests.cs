using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Customers;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Consultation des clients : réservée aux Admin actifs, recherche sans casse par nom ou e-mail,
/// pagination en base. Chaque test utilise son propre jeton de recherche.
/// </summary>
public class CustomerBackOfficeTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public CustomerBackOfficeTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Token() => "jeton" + Guid.NewGuid().ToString("N")[..8];

    private async Task<int> CreateStaffAsync(UserRole role, bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"staff-{Guid.NewGuid():N}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = "Martin",
            Role = role,
            IsActive = isActive,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private async Task InsertCustomerAsync(string firstName, string lastName, string email)
    {
        await using var db = _fixture.CreateContext();
        db.Customers.Add(new Customer
        {
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Phone = "0600000000",
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Admin_finds_customers_by_name_or_email_ignoring_case()
    {
        var token = Token();
        await InsertCustomerAsync("Alice", "Durand" + token, $"alice.{token}@example.test");
        await InsertCustomerAsync("Bruno", "Petit", $"bruno.{token}@example.test");
        var admin = await CreateStaffAsync(UserRole.Admin);

        await using var db = _fixture.CreateContext();
        var service = new CustomerBackOffice(db);

        var byName = await service.SearchAsync(admin, token.ToUpperInvariant(), 1, 20);
        byName.TotalCount.Should().Be(2);

        var byLastName = await service.SearchAsync(admin, "Durand" + token, 1, 20);
        byLastName.Items.Should().ContainSingle().Which.Email.Should().Be($"alice.{token}@example.test");
    }

    [Fact]
    public async Task Results_are_paginated_in_the_database()
    {
        var token = Token();
        for (var i = 1; i <= 3; i++)
        {
            await InsertCustomerAsync($"Prénom{i}", $"Nom{i}{token}", $"client{i}.{token}@example.test");
        }

        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = new CustomerBackOffice(db);

        var firstPage = await service.SearchAsync(admin, token, 1, 2);
        firstPage.Items.Should().HaveCount(2);
        firstPage.TotalCount.Should().Be(3);
        firstPage.TotalPages.Should().Be(2);

        var secondPage = await service.SearchAsync(admin, token, 2, 2);
        secondPage.Items.Should().ContainSingle();
    }

    [Fact]
    public async Task Employee_and_deactivated_administrator_get_no_customer()
    {
        var token = Token();
        await InsertCustomerAsync("Alice", "Durand" + token, $"alice.{token}@example.test");
        var employee = await CreateStaffAsync(UserRole.Employee);
        var deactivatedAdmin = await CreateStaffAsync(UserRole.Admin, isActive: false);

        await using var db = _fixture.CreateContext();
        var service = new CustomerBackOffice(db);

        foreach (var outsider in new[] { employee, deactivatedAdmin })
        {
            var result = await service.SearchAsync(outsider, token, 1, 20);
            result.TotalCount.Should().Be(0);
            result.Items.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task Page_size_is_capped_and_a_very_long_search_is_shortened_without_error()
    {
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = new CustomerBackOffice(db);

        var result = await service.SearchAsync(admin, new string('x', 500), 0, 1000);

        result.Page.Should().Be(1);
        result.PageSize.Should().Be(CustomerBackOffice.MaxPageSize);
        result.Items.Should().BeEmpty();
    }
}
