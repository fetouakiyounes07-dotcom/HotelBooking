using FluentAssertions;
using HotelBooking.Application.Accounts;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Accounts;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Le résultat dépend de la présence d'un administrateur : chaque test a sa propre base neuve
/// (xUnit crée une instance de la classe par test, donc un fixture par test).
/// </summary>
public sealed class AdminBootstrapServiceTests : IAsyncLifetime
{
    private const string Password = "Correct-Horse-42";
    private static readonly FixedTimeProvider Clock = new(2030);

    private readonly SqlServerDatabaseFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    private async Task<CreateFirstAdminResult> CreateFirstAdminAsync(string email, string password = Password)
    {
        await using var db = _fixture.CreateContext();
        var accounts = new UserAccountService(db, new PasswordHasher<User>(), Clock, NullLogger<UserAccountService>.Instance);
        var bootstrap = new AdminBootstrapService(db, accounts, NullLogger<AdminBootstrapService>.Instance);
        return await bootstrap.CreateFirstAdminAsync(email, password, "Camille", "Martin");
    }

    private async Task<int> CountAdminsAsync()
    {
        await using var db = _fixture.CreateContext();
        return await db.Users.CountAsync(u => u.Role == UserRole.Admin);
    }

    [Fact]
    public async Task Creates_first_admin_when_none_exists()
    {
        var result = await CreateFirstAdminAsync("admin@example.test");

        result.Status.Should().Be(CreateFirstAdminStatus.Created);
        result.Succeeded.Should().BeTrue();
        result.Error.Should().BeNull();
        result.User!.Id.Should().BePositive();
        result.User.Email.Should().Be("admin@example.test");
        result.User.IsActive.Should().BeTrue();

        await using var db = _fixture.CreateContext();
        (await db.Users.AnyAsync(u => u.Id == result.User.Id)).Should().BeTrue();
    }

    [Fact]
    public async Task Refuses_second_admin()
    {
        (await CreateFirstAdminAsync("admin@example.test")).Status.Should().Be(CreateFirstAdminStatus.Created);

        var second = await CreateFirstAdminAsync("other-admin@example.test");

        second.Status.Should().Be(CreateFirstAdminStatus.AdminAlreadyExists);
        second.User.Should().BeNull();
        second.Error.Should().BeNull();

        (await CountAdminsAsync()).Should().Be(1);
        await using var db = _fixture.CreateContext();
        (await db.Users.AnyAsync(u => u.Email == "other-admin@example.test")).Should().BeFalse();
    }

    [Fact]
    public async Task Refuses_too_short_password_and_creates_nothing()
    {
        var result = await CreateFirstAdminAsync("admin@example.test", new string('a', 11));

        result.Status.Should().Be(CreateFirstAdminStatus.Failed);
        result.Error.Should().Be(UserAccountError.PasswordTooShort);
        result.User.Should().BeNull();

        await using var db = _fixture.CreateContext();
        (await db.Users.AnyAsync()).Should().BeFalse();
    }

    [Fact]
    public async Task Created_account_has_admin_role()
    {
        var result = await CreateFirstAdminAsync("admin@example.test");

        result.User!.Role.Should().Be(UserRole.Admin);

        await using var db = _fixture.CreateContext();
        var stored = await db.Users.AsNoTracking().SingleAsync(u => u.Id == result.User.Id);
        stored.Role.Should().Be(UserRole.Admin);
    }
}
