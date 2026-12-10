using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Spa;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Liste des demandes en attente pour le back-office. Base propre à la classe : aucune autre demande que
/// celles créées ici. S'appuie sur le seed : prestations du spa 1 (« Massage Relaxant à l'Huile d'Argan ») et suivantes.
/// </summary>
public class SpaPendingRequestsTests : IClassFixture<SqlServerDatabaseFixture>, IAsyncLifetime
{
    private const int MassageId = 1;

    private readonly SqlServerDatabaseFixture _fixture;
    private int _customerId;
    private int _staffUserId;

    public SpaPendingRequestsTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    public async Task InitializeAsync()
    {
        await using var db = _fixture.CreateContext();

        // Base partagée par la classe : on repart d'une table vide à chaque test.
        db.SpaBookingRequests.RemoveRange(db.SpaBookingRequests);
        var customer = new Customer
        {
            FirstName = "Alice",
            LastName = "Durand",
            Email = $"pending-{Guid.NewGuid():N}@example.test",
            Phone = "0600000000",
            CreatedAtUtc = DateTime.UtcNow
        };
        // Auteur des décisions (contrainte CK_SpaBookingRequests_Decision).
        var staff = new User
        {
            Email = $"staff-{Guid.NewGuid():N}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = "Martin",
            Role = UserRole.Employee,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Customers.Add(customer);
        db.Users.Add(staff);
        await db.SaveChangesAsync();
        _customerId = customer.Id;
        _staffUserId = staff.Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<int> AddRequestAsync(DateOnly date, TimeOnly time, SpaRequestStatus status = SpaRequestStatus.Pending)
    {
        await using var db = _fixture.CreateContext();
        var request = new SpaBookingRequest
        {
            CustomerId = _customerId,
            SpaServiceId = MassageId,
            RequestedDate = date,
            RequestedTime = time,
            Notes = "Pression douce",
            Status = status,
            CreatedAtUtc = DateTime.UtcNow
        };
        if (SpaRequestStatusRules.IsStaffDecision(status))
        {
            request.DecidedByUserId = _staffUserId;
            request.DecidedAtUtc = DateTime.UtcNow;
        }

        db.SpaBookingRequests.Add(request);
        await db.SaveChangesAsync();
        return request.Id;
    }

    private async Task<Application.Common.PagedResult<Application.Spa.PendingSpaRequestDto>> GetPendingAsync(int page, int pageSize)
    {
        await using var db = _fixture.CreateContext();
        var repository = new SpaBookingRequestRepository(
            db, new FixedTimeProvider(2026, 12, 8), NullLogger<SpaBookingRequestRepository>.Instance);
        return await repository.GetPendingAsync(page, pageSize);
    }

    [Fact]
    public async Task GetPending_returns_only_pending_requests_sorted_by_date_then_time()
    {
        var later = await AddRequestAsync(new DateOnly(2026, 12, 20), new TimeOnly(10, 0));
        var afternoon = await AddRequestAsync(new DateOnly(2026, 12, 15), new TimeOnly(16, 0));
        var morning = await AddRequestAsync(new DateOnly(2026, 12, 15), new TimeOnly(9, 30));
        await AddRequestAsync(new DateOnly(2026, 12, 10), new TimeOnly(11, 0), SpaRequestStatus.Confirmed);
        await AddRequestAsync(new DateOnly(2026, 12, 11), new TimeOnly(11, 0), SpaRequestStatus.Declined);
        await AddRequestAsync(new DateOnly(2026, 12, 12), new TimeOnly(11, 0), SpaRequestStatus.Cancelled);

        var result = await GetPendingAsync(page: 1, pageSize: 20);

        result.TotalCount.Should().Be(3);
        result.Items.Select(r => r.Id).Should().Equal(morning, afternoon, later);
    }

    [Fact]
    public async Task GetPending_projects_customer_service_and_notes()
    {
        var id = await AddRequestAsync(new DateOnly(2026, 12, 15), new TimeOnly(14, 30));

        var result = await GetPendingAsync(page: 1, pageSize: 20);

        var item = result.Items.Should().ContainSingle().Subject;
        item.Id.Should().Be(id);
        item.RequestedDate.Should().Be(new DateOnly(2026, 12, 15));
        item.RequestedTime.Should().Be(new TimeOnly(14, 30));
        item.CustomerId.Should().Be(_customerId);
        item.CustomerName.Should().Be("Alice Durand");
        item.ServiceName.Should().Be("Massage Relaxant à l'Huile d'Argan");
        item.DurationMinutes.Should().BePositive();
        item.Notes.Should().Be("Pression douce");
    }

    [Fact]
    public async Task GetPending_is_paged_on_the_server()
    {
        for (var hour = 9; hour < 14; hour++)
        {
            await AddRequestAsync(new DateOnly(2026, 12, 15), new TimeOnly(hour, 0));
        }

        var page2 = await GetPendingAsync(page: 2, pageSize: 2);

        page2.TotalCount.Should().Be(5);
        page2.TotalPages.Should().Be(3);
        page2.Items.Select(r => r.RequestedTime).Should().Equal(new TimeOnly(11, 0), new TimeOnly(12, 0));
    }
}
