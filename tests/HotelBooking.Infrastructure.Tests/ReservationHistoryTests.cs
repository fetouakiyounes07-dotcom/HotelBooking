using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>Historique d'un client : chaque test crée son propre client, la base est partagée par la classe.</summary>
public class ReservationHistoryTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly FixedTimeProvider Clock = new(2030);
    private static int _nextReferenceNumber = 5000;

    private readonly SqlServerDatabaseFixture _fixture;

    public ReservationHistoryTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private async Task<int> InsertCustomerWithReservationsAsync(params (DateOnly CheckIn, ReservationStatus Status)[] stays)
    {
        await using var db = _fixture.CreateContext();
        var customer = new Customer
        {
            FirstName = "Test",
            LastName = "Historique",
            Email = $"history-{Guid.NewGuid():N}@example.test",
            Phone = "+33 6 00 00 00 00",
            CreatedAtUtc = DateTime.UtcNow
        };

        foreach (var (checkIn, status) in stays)
        {
            var checkOut = checkIn.AddDays(2);
            customer.Reservations.Add(new Reservation
            {
                Reference = ReservationReference.Format(1990, Interlocked.Increment(ref _nextReferenceNumber)),
                RoomId = SeedIds.Room101,
                CheckIn = checkIn,
                CheckOut = checkOut,
                Adults = 1,
                Children = 0,
                Status = status,
                NightlyPrice = 75m,
                TotalAmount = ReservationRules.ComputeTotal(75m, checkIn, checkOut),
                CreatedAtUtc = DateTime.UtcNow
            });
        }

        db.Customers.Add(customer);
        await db.SaveChangesAsync();
        return customer.Id;
    }

    [Fact]
    public async Task Returns_only_the_customer_reservations_latest_check_in_first_with_all_statuses()
    {
        var customerId = await InsertCustomerWithReservationsAsync(
            (D(2035, 3, 1), ReservationStatus.Cancelled),
            (D(2035, 5, 1), ReservationStatus.Pending),
            (D(2035, 1, 1), ReservationStatus.CheckedOut));

        await using var db = _fixture.CreateContext();
        var page = await SqlServerDatabaseFixture.CreateRepository(db, Clock).GetByCustomerAsync(customerId, 1, 10);

        page.TotalCount.Should().Be(3);
        page.Items.Should().OnlyContain(r => r.CustomerId == customerId);
        page.Items.Select(r => r.CheckIn).Should().Equal(D(2035, 5, 1), D(2035, 3, 1), D(2035, 1, 1));
        page.Items.Select(r => r.Status).Should().Equal(
            ReservationStatus.Pending, ReservationStatus.Cancelled, ReservationStatus.CheckedOut);
        page.Items[0].RoomNumber.Should().Be("101");
        page.Items[0].TotalAmount.Should().Be(150m);
    }

    [Fact]
    public async Task Paginates_server_side()
    {
        var customerId = await InsertCustomerWithReservationsAsync(
            (D(2036, 1, 1), ReservationStatus.Pending),
            (D(2036, 2, 1), ReservationStatus.Pending),
            (D(2036, 3, 1), ReservationStatus.Pending));

        await using var db = _fixture.CreateContext();
        var page = await SqlServerDatabaseFixture.CreateRepository(db, Clock).GetByCustomerAsync(customerId, 2, 2);

        page.TotalCount.Should().Be(3);
        page.TotalPages.Should().Be(2);
        page.Items.Select(r => r.CheckIn).Should().Equal(D(2036, 1, 1));
    }

    [Fact]
    public async Task Returns_an_empty_page_for_a_customer_without_reservations()
    {
        var customerId = await InsertCustomerWithReservationsAsync();

        await using var db = _fixture.CreateContext();
        var page = await SqlServerDatabaseFixture.CreateRepository(db, Clock).GetByCustomerAsync(customerId, 1, 10);

        page.TotalCount.Should().Be(0);
        page.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Next_reservation_is_the_nearest_current_or_upcoming_stay_in_an_occupying_status()
    {
        var customerId = await InsertCustomerWithReservationsAsync(
            (D(2037, 6, 1), ReservationStatus.Confirmed),
            (D(2037, 4, 1), ReservationStatus.Cancelled),   // plus proche, mais annulée
            (D(2037, 5, 1), ReservationStatus.Pending),
            (D(2037, 3, 1), ReservationStatus.CheckedOut)); // terminée

        await using var db = _fixture.CreateContext();
        var next = await SqlServerDatabaseFixture.CreateRepository(db, Clock)
            .GetNextForCustomerAsync(customerId, D(2037, 3, 15));

        next.Should().NotBeNull();
        next!.CheckIn.Should().Be(D(2037, 5, 1));
        next.Status.Should().Be(ReservationStatus.Pending);
        next.RoomNumber.Should().Be("101");
    }

    [Fact]
    public async Task Next_reservation_includes_a_stay_in_progress_but_not_one_ending_today()
    {
        // Séjours de deux nuits : [1er, 3) et [10, 12).
        var customerId = await InsertCustomerWithReservationsAsync(
            (D(2038, 1, 1), ReservationStatus.CheckedIn),
            (D(2038, 1, 10), ReservationStatus.Confirmed));

        await using var db = _fixture.CreateContext();
        var repository = SqlServerDatabaseFixture.CreateRepository(db, Clock);

        (await repository.GetNextForCustomerAsync(customerId, D(2038, 1, 2)))!.CheckIn.Should().Be(D(2038, 1, 1));
        (await repository.GetNextForCustomerAsync(customerId, D(2038, 1, 3)))!.CheckIn.Should().Be(D(2038, 1, 10));
        (await repository.GetNextForCustomerAsync(customerId, D(2038, 1, 12))).Should().BeNull();
    }
}
