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

/// <summary>Chaque test utilise son propre e-mail : la base est partagée par la classe et l'ordre d'exécution est libre.</summary>
public class UserAccountServiceTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const string Password = "Correct-Horse-42";
    private static readonly FixedTimeProvider Clock = new(2030);

    private readonly SqlServerDatabaseFixture _fixture;

    public UserAccountServiceTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.test";

    private static UserAccountService CreateService(HotelDbContext db)
        => new(db, new PasswordHasher<User>(), Clock, NullLogger<UserAccountService>.Instance);

    private async Task<CreateUserResult> CreateAsync(string email, string password = Password, UserRole? role = UserRole.Employee)
    {
        await using var db = _fixture.CreateContext();
        return await CreateService(db).CreateAsync(new CreateUserRequest(email, password, "Camille", "Martin", role));
    }

    private async Task<VerifyPasswordResult> VerifyAsync(string email, string password)
    {
        await using var db = _fixture.CreateContext();
        return await CreateService(db).VerifyPasswordAsync(email, password);
    }

    [Fact]
    public async Task Create_stores_user_with_lowercase_email()
    {
        var email = UniqueEmail();

        var result = await CreateAsync("  " + email.ToUpperInvariant() + " ", role: UserRole.Admin);

        result.Succeeded.Should().BeTrue();
        result.User!.Id.Should().BePositive();
        result.User.Email.Should().Be(email);
        result.User.Role.Should().Be(UserRole.Admin);
        result.User.IsActive.Should().BeTrue();
        result.User.CreatedAtUtc.Should().Be(Clock.GetUtcNow().UtcDateTime);

        await using var db = _fixture.CreateContext();
        var stored = await db.Users.AsNoTracking().SingleAsync(u => u.Id == result.User.Id);
        stored.Email.Should().Be(email);
        stored.FirstName.Should().Be("Camille");
        stored.LastName.Should().Be("Martin");
    }

    [Fact]
    public async Task Create_rejects_duplicate_email_even_with_different_case()
    {
        var email = UniqueEmail();
        (await CreateAsync(email)).Succeeded.Should().BeTrue();

        var duplicate = await CreateAsync(email.ToUpperInvariant());

        duplicate.Succeeded.Should().BeFalse();
        duplicate.Error.Should().Be(UserAccountError.EmailAlreadyUsed);

        await using var db = _fixture.CreateContext();
        (await db.Users.CountAsync(u => u.Email == email)).Should().Be(1);
    }

    [Fact]
    public async Task Create_rejects_missing_role()
    {
        var email = UniqueEmail();

        var result = await CreateAsync(email, role: null);

        result.Error.Should().Be(UserAccountError.RoleRequired);
        await using var db = _fixture.CreateContext();
        (await db.Users.AnyAsync(u => u.Email == email)).Should().BeFalse();
    }

    [Theory]
    [InlineData(11, UserAccountError.PasswordTooShort)]
    [InlineData(129, UserAccountError.PasswordTooLong)]
    public async Task Create_rejects_password_outside_length_bounds(int length, UserAccountError expected)
    {
        var result = await CreateAsync(UniqueEmail(), new string('a', length));

        result.Error.Should().Be(expected);
    }

    [Fact]
    public async Task Verify_rejects_wrong_password()
    {
        var email = UniqueEmail();
        (await CreateAsync(email)).Succeeded.Should().BeTrue();

        var result = await VerifyAsync(email, Password + "x");

        result.Succeeded.Should().BeFalse();
        result.User.Should().BeNull();
    }

    [Fact]
    public async Task Verify_rejects_unknown_email()
    {
        var result = await VerifyAsync(UniqueEmail(), Password);

        result.Succeeded.Should().BeFalse();
    }

    [Fact]
    public async Task Verify_accepts_correct_password_with_any_email_case()
    {
        var email = UniqueEmail();
        var created = await CreateAsync(email);

        var result = await VerifyAsync(" " + email.ToUpperInvariant(), Password);

        result.Succeeded.Should().BeTrue();
        result.User!.Id.Should().Be(created.User!.Id);
        result.User.Email.Should().Be(email);
    }

    [Fact]
    public async Task Stored_hash_is_never_the_password()
    {
        var email = UniqueEmail();
        var created = await CreateAsync(email);

        await using var db = _fixture.CreateContext();
        var hash = await db.Users.Where(u => u.Id == created.User!.Id).Select(u => u.PasswordHash).SingleAsync();

        hash.Should().NotBeNullOrWhiteSpace();
        hash.Should().NotBe(Password);
        hash.Should().NotContain(Password);
    }
}
