using FluentAssertions;
using HotelBooking.Application.Staff;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Accounts;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Staff;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using HotelBooking.Application.Accounts;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Gestion du personnel. Chaque test crée ses propres comptes (e-mails et noms uniques) ; aucun compte de seed n'est modifié.
/// </summary>
public class StaffManagementTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const string StrongPassword = "Mot-de-passe-test-2044";

    private readonly SqlServerDatabaseFixture _fixture;

    public StaffManagementTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Token() => Guid.NewGuid().ToString("N")[..10];

    private async Task<int> InsertUserAsync(UserRole role, bool isActive = true, string? email = null, string? lastName = null)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = email ?? $"staff-{Token()}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = lastName ?? "Martin" + Token(),
            Role = role,
            IsActive = isActive,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private static StaffManagement CreateService(HotelDbContext db)
    {
        var accounts = new UserAccountService(
            db, new PasswordHasher<User>(), new FixedTimeProvider(2044, 6, 15), NullLogger<UserAccountService>.Instance);
        return new StaffManagement(db, accounts, NullLogger<StaffManagement>.Instance);
    }

    private static CreateStaffRequest Request(string email, UserRole role = UserRole.Employee, string password = StrongPassword)
        => new(email, password, "Nadia", "Benali", role);

    [Fact]
    public async Task Non_administrators_see_no_staff_and_change_nothing()
    {
        var employee = await InsertUserAsync(UserRole.Employee);
        var target = await InsertUserAsync(UserRole.Employee);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        (await service.GetStaffAsync(employee, null, 1, 20)).Items.Should().BeEmpty();
        (await service.CreateAsync(employee, Request($"nouveau-{Token()}@example.test"))).Error.Should().Be(StaffError.NotAuthorized);
        (await service.SetActiveAsync(employee, target, false)).Error.Should().Be(StaffError.NotAuthorized);
        (await db.Users.AsNoTracking().SingleAsync(u => u.Id == target)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task An_administrator_creates_an_employee_with_a_normalized_email()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var token = Token();
        var email = $"  Nadia.{token}@Example.Test ";
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var result = await service.CreateAsync(admin, Request(email));

        result.Succeeded.Should().BeTrue();
        result.Member!.Email.Should().Be($"nadia.{token}@example.test");
        result.Member.Role.Should().Be(UserRole.Employee);
        result.Member.IsActive.Should().BeTrue();
        var listed = await service.GetStaffAsync(admin, token, 1, 20);
        listed.Items.Should().ContainSingle(m => m.Id == result.Member.Id);
    }

    [Fact]
    public async Task Customer_accounts_cannot_be_created_from_the_back_office()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var email = $"client-{Token()}@example.test";
        await using var db = _fixture.CreateContext();

        var result = await CreateService(db).CreateAsync(admin, Request(email, UserRole.Customer));

        result.Error.Should().Be(StaffError.InvalidRole);
        (await db.Users.AnyAsync(u => u.Email == email)).Should().BeFalse();
    }

    [Fact]
    public async Task A_used_email_is_refused_with_the_account_reason()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var email = $"deja-{Token()}@example.test";
        await InsertUserAsync(UserRole.Employee, email: email);
        await using var db = _fixture.CreateContext();

        var result = await CreateService(db).CreateAsync(admin, Request(email));

        result.Error.Should().Be(StaffError.AccountRejected);
        result.AccountError.Should().Be(UserAccountError.EmailAlreadyUsed);
    }

    [Fact]
    public async Task A_short_password_is_refused_with_the_account_reason()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();

        var result = await CreateService(db).CreateAsync(admin, Request($"court-{Token()}@example.test", password: "court"));

        result.Error.Should().Be(StaffError.AccountRejected);
        result.AccountError.Should().Be(UserAccountError.PasswordTooShort);
    }

    [Fact]
    public async Task An_employee_can_be_deactivated_and_reactivated()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var employee = await InsertUserAsync(UserRole.Employee);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var off = await service.SetActiveAsync(admin, employee, false);
        off.Succeeded.Should().BeTrue();
        off.Member!.IsActive.Should().BeFalse();

        var on = await service.SetActiveAsync(admin, employee, true);
        on.Member!.IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task An_administrator_cannot_deactivate_their_own_account()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();

        var result = await CreateService(db).SetActiveAsync(admin, admin, false);

        result.Error.Should().Be(StaffError.CannotDeactivateOwnAccount);
        (await db.Users.AsNoTracking().SingleAsync(u => u.Id == admin)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Customer_accounts_are_not_managed_here()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var customer = await InsertUserAsync(UserRole.Customer);
        await using var db = _fixture.CreateContext();

        var result = await CreateService(db).SetActiveAsync(admin, customer, false);

        result.Error.Should().Be(StaffError.NotFound);
        (await db.Users.AsNoTracking().SingleAsync(u => u.Id == customer)).IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task An_unknown_account_is_not_found()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();

        var result = await CreateService(db).SetActiveAsync(admin, int.MaxValue, false);

        result.Error.Should().Be(StaffError.NotFound);
    }

    [Fact]
    public async Task The_list_is_searched_and_paginated()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        var token = Token();
        var lastName = "Recherche" + token;
        for (var i = 0; i < 3; i++)
        {
            await InsertUserAsync(UserRole.Employee, lastName: lastName);
        }

        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var firstPage = await service.GetStaffAsync(admin, token, 1, 2);
        var secondPage = await service.GetStaffAsync(admin, token, 2, 2);

        firstPage.TotalCount.Should().Be(3);
        firstPage.Items.Should().HaveCount(2);
        firstPage.TotalPages.Should().Be(2);
        secondPage.Items.Should().ContainSingle();
        firstPage.Items.Concat(secondPage.Items).Should().OnlyContain(m => m.LastName == lastName);
    }
}
