using FluentAssertions;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Spa;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>S'appuie sur le seed : clients 1 à 3, prestations du spa 1 à 10 (actives).</summary>
public class SpaBookingRequestRepositoryTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const int MassageId = 1;
    private static readonly DateOnly Today = new(2026, 12, 8);

    private readonly SqlServerDatabaseFixture _fixture;

    public SpaBookingRequestRepositoryTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static SpaBookingRequestRepository CreateRepository(HotelDbContext db)
        => new(db, new FixedTimeProvider(2026, 12, 8), NullLogger<SpaBookingRequestRepository>.Instance);

    private async Task<CreateSpaBookingRequestResult> CreateAsync(CreateSpaBookingRequest request)
    {
        await using var db = _fixture.CreateContext();
        return await CreateRepository(db).CreateAsync(request, Today);
    }

    private async Task<int> CreateCustomerAsync()
    {
        await using var db = _fixture.CreateContext();
        var customer = new Customer
        {
            FirstName = "Test", LastName = "Spa", Email = $"spa-{Guid.NewGuid():N}@example.test",
            Phone = "0600000000", CreatedAtUtc = DateTime.UtcNow
        };
        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        return customer.Id;
    }

    [Fact]
    public async Task Create_stores_a_pending_request_with_trimmed_notes()
    {
        var customerId = await CreateCustomerAsync();

        var result = await CreateAsync(new CreateSpaBookingRequest(
            customerId, MassageId, Today.AddDays(3), new TimeOnly(14, 30, 45), "  Pression douce  "));

        result.Succeeded.Should().BeTrue();
        result.Request!.Status.Should().Be(SpaRequestStatus.Pending);
        result.Request.ServiceName.Should().Be("Massage Relaxant à l'Huile d'Argan");
        result.Request.CategoryName.Should().Be("Massages");

        await using var db = _fixture.CreateContext();
        var stored = await db.SpaBookingRequests.SingleAsync(r => r.Id == result.Request.Id);
        stored.CustomerId.Should().Be(customerId);
        stored.RequestedDate.Should().Be(Today.AddDays(3));
        stored.RequestedTime.Should().Be(new TimeOnly(14, 30));
        stored.Notes.Should().Be("Pression douce");
        stored.Status.Should().Be(SpaRequestStatus.Pending);
        stored.CreatedAtUtc.Should().Be(new DateTime(2026, 12, 8, 12, 0, 0));
    }

    [Fact]
    public async Task Create_accepts_today_and_boundary_hours()
    {
        var customerId = await CreateCustomerAsync();

        (await CreateAsync(new CreateSpaBookingRequest(customerId, MassageId, Today, new TimeOnly(9, 0), null)))
            .Succeeded.Should().BeTrue();
        (await CreateAsync(new CreateSpaBookingRequest(customerId, MassageId, Today, new TimeOnly(19, 30), "   ")))
            .Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task Create_rejects_past_date()
    {
        var result = await CreateAsync(new CreateSpaBookingRequest(
            SeedIds.Customer1, MassageId, Today.AddDays(-1), new TimeOnly(10, 0), null));

        result.Error.Should().Be(SpaBookingRequestError.DateInPast);
    }

    [Theory]
    [InlineData(8, 59)]
    [InlineData(19, 31)]
    public async Task Create_rejects_time_outside_opening_hours(int hour, int minute)
    {
        var result = await CreateAsync(new CreateSpaBookingRequest(
            SeedIds.Customer1, MassageId, Today.AddDays(1), new TimeOnly(hour, minute), null));

        result.Error.Should().Be(SpaBookingRequestError.OutsideOpeningHours);
    }

    [Fact]
    public async Task Create_rejects_notes_over_500_characters()
    {
        var result = await CreateAsync(new CreateSpaBookingRequest(
            SeedIds.Customer1, MassageId, Today.AddDays(1), new TimeOnly(10, 0), new string('a', 501)));

        result.Error.Should().Be(SpaBookingRequestError.NotesTooLong);
    }

    [Fact]
    public async Task Create_rejects_unknown_service_and_customer()
    {
        (await CreateAsync(new CreateSpaBookingRequest(SeedIds.Customer1, 999_999, Today.AddDays(1), new TimeOnly(10, 0), null)))
            .Error.Should().Be(SpaBookingRequestError.ServiceNotFound);
        (await CreateAsync(new CreateSpaBookingRequest(999_999, MassageId, Today.AddDays(1), new TimeOnly(10, 0), null)))
            .Error.Should().Be(SpaBookingRequestError.CustomerNotFound);
    }

    [Fact]
    public async Task Create_rejects_inactive_service()
    {
        int serviceId;
        await using (var db = _fixture.CreateContext())
        {
            var service = new SpaService
            {
                CategoryId = 1, Name = $"Retirée {Guid.NewGuid():N}", DurationMinutes = 30, Price = 10m, IsActive = false
            };
            db.SpaServices.Add(service);
            await db.SaveChangesAsync();
            serviceId = service.Id;
        }

        var result = await CreateAsync(new CreateSpaBookingRequest(
            SeedIds.Customer1, serviceId, Today.AddDays(1), new TimeOnly(10, 0), null));

        result.Error.Should().Be(SpaBookingRequestError.ServiceInactive);
    }

    [Fact]
    public async Task GetByCustomer_returns_only_own_requests_latest_date_first_paged()
    {
        var customerId = await CreateCustomerAsync();
        var otherCustomerId = await CreateCustomerAsync();

        await CreateAsync(new CreateSpaBookingRequest(customerId, MassageId, Today.AddDays(1), new TimeOnly(10, 0), null));
        await CreateAsync(new CreateSpaBookingRequest(customerId, 3, Today.AddDays(5), new TimeOnly(9, 0), null));
        await CreateAsync(new CreateSpaBookingRequest(customerId, 5, Today.AddDays(5), new TimeOnly(18, 0), null));
        await CreateAsync(new CreateSpaBookingRequest(otherCustomerId, MassageId, Today.AddDays(9), new TimeOnly(10, 0), null));

        await using var db = _fixture.CreateContext();
        var repository = CreateRepository(db);

        var firstPage = await repository.GetByCustomerAsync(customerId, 1, 2);
        var secondPage = await repository.GetByCustomerAsync(customerId, 2, 2);

        firstPage.TotalCount.Should().Be(3);
        firstPage.TotalPages.Should().Be(2);
        firstPage.Items.Select(r => (r.RequestedDate, r.RequestedTime)).Should().Equal(
            (Today.AddDays(5), new TimeOnly(18, 0)),
            (Today.AddDays(5), new TimeOnly(9, 0)));
        secondPage.Items.Should().ContainSingle()
            .Which.RequestedDate.Should().Be(Today.AddDays(1));
    }

    [Theory]
    [InlineData(8, 0)]
    [InlineData(21, 0)]
    public async Task Database_rejects_time_outside_opening_hours(int hour, int minute)
    {
        await using var db = _fixture.CreateContext();
        db.SpaBookingRequests.Add(new SpaBookingRequest
        {
            CustomerId = SeedIds.Customer1, SpaServiceId = MassageId, RequestedDate = Today.AddDays(1),
            RequestedTime = new TimeOnly(hour, minute), CreatedAtUtc = DateTime.UtcNow
        });

        var act = () => db.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>();
    }
}
