using FluentAssertions;
using HotelBooking.Application.Abstractions;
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
public class RegistrationServiceTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const string Password = "Correct-Horse-42";
    private const string Phone = "+33 6 12 34 56 78";
    private static readonly FixedTimeProvider Clock = new(2030);

    private readonly SqlServerDatabaseFixture _fixture;

    public RegistrationServiceTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string UniqueEmail() => $"client-{Guid.NewGuid():N}@example.test";

    private static UserAccountService CreateUserAccounts(HotelDbContext db)
        => new(db, new PasswordHasher<User>(), Clock, NullLogger<UserAccountService>.Instance);

    /// <summary>Câblage identique à AddInfrastructure : les deux services partagent le même DbContext.</summary>
    private static RegistrationService CreateService(HotelDbContext db, IUserAccountService? userAccounts = null)
        => new(db, userAccounts ?? CreateUserAccounts(db), NullLogger<RegistrationService>.Instance);

    private static RegisterCustomerRequest Request(string email, string phone = Phone)
        => new(email, Password, " Camille ", " Martin ", phone);

    private async Task<RegisterCustomerResult> RegisterAsync(RegisterCustomerRequest request)
    {
        await using var db = _fixture.CreateContext();
        return await CreateService(db).RegisterCustomerAsync(request);
    }

    [Fact]
    public async Task Register_creates_customer_account_with_verifiable_password()
    {
        var email = UniqueEmail();

        var result = await RegisterAsync(Request(email));

        result.Succeeded.Should().BeTrue();
        result.Error.Should().BeNull();
        result.User!.Id.Should().BePositive();
        result.User.Email.Should().Be(email);
        result.User.Role.Should().Be(UserRole.Customer);
        result.User.IsActive.Should().BeTrue();
        result.CustomerId.Should().BePositive();

        await using var db = _fixture.CreateContext();
        var stored = await db.Users.AsNoTracking().SingleAsync(u => u.Id == result.User.Id);
        stored.Role.Should().Be(UserRole.Customer);
        stored.PasswordHash.Should().NotBeNullOrEmpty().And.NotContain(Password);

        var verified = await CreateUserAccounts(db).VerifyPasswordAsync(email, Password);
        verified.Succeeded.Should().BeTrue();
        verified.User!.Id.Should().Be(result.User.Id);
    }

    [Fact]
    public async Task Register_links_new_customer_to_user()
    {
        var email = UniqueEmail();

        var result = await RegisterAsync(Request(email.ToUpperInvariant(), phone: "  01 23 45 67 89 "));

        result.Succeeded.Should().BeTrue();

        await using var db = _fixture.CreateContext();
        var customer = await db.Customers.AsNoTracking()
            .Include(c => c.User)
            .SingleAsync(c => c.Id == result.CustomerId);

        customer.UserId.Should().Be(result.User!.Id);
        customer.User.Should().NotBeNull();
        customer.User!.Email.Should().Be(email);
        customer.FirstName.Should().Be("Camille");
        customer.LastName.Should().Be("Martin");
        customer.Email.Should().Be(email);
        customer.Phone.Should().Be("01 23 45 67 89");
        customer.CreatedAtUtc.Should().Be(Clock.GetUtcNow().UtcDateTime);

        var user = await db.Users.AsNoTracking()
            .Include(u => u.CustomerProfile)
            .SingleAsync(u => u.Id == result.User.Id);
        user.CustomerProfile.Should().NotBeNull();
        user.CustomerProfile!.Id.Should().Be(result.CustomerId);
    }

    [Fact]
    public async Task Register_rejects_duplicate_email_without_creating_customer()
    {
        var email = UniqueEmail();
        (await RegisterAsync(Request(email))).Succeeded.Should().BeTrue();

        var duplicate = await RegisterAsync(Request("  " + email.ToUpperInvariant() + " "));

        duplicate.Succeeded.Should().BeFalse();
        duplicate.Error.Should().Be(RegistrationError.EmailAlreadyUsed);
        duplicate.User.Should().BeNull();
        duplicate.CustomerId.Should().BeNull();

        await using var db = _fixture.CreateContext();
        (await db.Users.CountAsync(u => u.Email == email)).Should().Be(1);
        (await db.Customers.CountAsync(c => c.Email == email)).Should().Be(1);
    }

    [Fact]
    public async Task Register_never_attaches_to_existing_customer_with_same_email()
    {
        string seedEmail;
        await using (var db = _fixture.CreateContext())
        {
            seedEmail = (await db.Customers.AsNoTracking().SingleAsync(c => c.Id == SeedIds.Customer2)).Email;
        }

        var result = await RegisterAsync(Request(seedEmail));

        result.Succeeded.Should().BeTrue();
        result.CustomerId.Should().NotBe(SeedIds.Customer2);

        await using var check = _fixture.CreateContext();
        var seedCustomer = await check.Customers.AsNoTracking().SingleAsync(c => c.Id == SeedIds.Customer2);
        seedCustomer.UserId.Should().BeNull();
        (await check.Customers.SingleAsync(c => c.Id == result.CustomerId)).UserId.Should().Be(result.User!.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("06 12 34 abc")]
    [InlineData("06+12345678")]
    public async Task Register_rejects_invalid_phone_without_creating_anything(string phone)
    {
        var email = UniqueEmail();

        var result = await RegisterAsync(Request(email, phone));

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(RegistrationError.InvalidPhone);

        await using var db = _fixture.CreateContext();
        (await db.Users.AnyAsync(u => u.Email == email)).Should().BeFalse();
        (await db.Customers.AnyAsync(c => c.Email == email)).Should().BeFalse();
    }

    [Theory]
    [InlineData("pas-un-email", Password, RegistrationError.InvalidEmail)]
    [InlineData(null, "court", RegistrationError.PasswordTooShort)]
    public async Task Register_maps_account_refusals(string? email, string password, RegistrationError expected)
    {
        var result = await RegisterAsync(new RegisterCustomerRequest(email ?? UniqueEmail(), password, "Camille", "Martin", Phone));

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(expected);
    }

    [Fact]
    public async Task Register_rolls_back_user_when_customer_creation_fails()
    {
        var email = UniqueEmail();
        using var cancellation = new CancellationTokenSource();

        await using (var db = _fixture.CreateContext())
        {
            // Le compte est créé, puis l'annulation fait échouer l'enregistrement de la fiche Customer.
            var userAccounts = new CancelAfterCreate(CreateUserAccounts(db), cancellation);
            var act = () => CreateService(db, userAccounts).RegisterCustomerAsync(Request(email), cancellation.Token);

            await act.Should().ThrowAsync<OperationCanceledException>();
            userAccounts.UserCreated.Should().BeTrue();
            db.ChangeTracker.Entries().Should().BeEmpty();
        }

        await using var check = _fixture.CreateContext();
        (await check.Users.AnyAsync(u => u.Email == email)).Should().BeFalse();
        (await check.Customers.AnyAsync(c => c.Email == email)).Should().BeFalse();
    }

    /// <summary>Annule le jeton juste après la création du compte, pour provoquer un échec entre les deux écritures.</summary>
    private sealed class CancelAfterCreate(IUserAccountService inner, CancellationTokenSource cancellation) : IUserAccountService
    {
        public bool UserCreated { get; private set; }

        public async Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
        {
            var result = await inner.CreateAsync(request, cancellationToken);
            UserCreated = result.Succeeded;
            await cancellation.CancelAsync();
            return result;
        }

        public Task<VerifyPasswordResult> VerifyPasswordAsync(string email, string password, CancellationToken cancellationToken = default)
            => inner.VerifyPasswordAsync(email, password, cancellationToken);
    }
}
