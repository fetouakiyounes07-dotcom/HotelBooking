using System.Text.RegularExpressions;
using FluentAssertions;
using HotelBooking.Application.Reservations;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>Chaque test utilise sa propre chambre ou sa propre plage de dates : la base est partagée par la classe.</summary>
public class ReservationRepositoryTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly FixedTimeProvider Clock = new(2030);
    private readonly SqlServerDatabaseFixture _fixture;

    public ReservationRepositoryTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static DateOnly D(int year, int month, int day) => new(year, month, day);

    private async Task<CreateReservationResult> CreateAsync(
        int roomId, DateOnly checkIn, DateOnly checkOut, int adults = 1, int children = 0,
        int customerId = SeedIds.Customer1)
    {
        await using var db = _fixture.CreateContext();
        var repository = SqlServerDatabaseFixture.CreateRepository(db, Clock);
        return await repository.CreateAsync(new CreateReservationRequest(customerId, roomId, checkIn, checkOut, adults, children));
    }

    [Fact]
    public async Task Create_freezes_price_and_assigns_a_reference()
    {
        var result = await CreateAsync(SeedIds.Room101, D(2030, 3, 1), D(2030, 3, 4));

        result.Succeeded.Should().BeTrue();
        var created = result.Reservation!;
        created.Reference.Should().MatchRegex(@"^HB-2030-\d{4}$");
        created.Status.Should().Be(ReservationStatus.Pending);
        created.NightlyPrice.Should().Be(75.00m);
        created.TotalAmount.Should().Be(225.00m);
        created.RoomNumber.Should().Be("101");

        await using var db = _fixture.CreateContext();
        var stored = await SqlServerDatabaseFixture.CreateRepository(db, Clock).GetByReferenceAsync(created.Reference);
        stored.Should().BeEquivalentTo(created);
    }

    [Fact]
    public async Task Stored_amounts_do_not_change_when_room_type_price_changes()
    {
        var result = await CreateAsync(SeedIds.Room102, D(2030, 4, 1), D(2030, 4, 3));
        result.Succeeded.Should().BeTrue();

        await using (var db = _fixture.CreateContext())
        {
            await db.RoomTypes.Where(t => t.Id == SeedIds.RoomTypeSimple)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.PricePerNight, 999m));
        }

        try
        {
            await using var db = _fixture.CreateContext();
            var stored = await SqlServerDatabaseFixture.CreateRepository(db, Clock).GetByIdAsync(result.Reservation!.Id);

            stored!.NightlyPrice.Should().Be(75.00m);
            stored.TotalAmount.Should().Be(150.00m);
        }
        finally
        {
            await using var db = _fixture.CreateContext();
            await db.RoomTypes.Where(t => t.Id == SeedIds.RoomTypeSimple)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.PricePerNight, 75m));
        }
    }

    [Theory]
    [InlineData(12, 14)]  // chevauche les deux réservations seed de la 103
    [InlineData(9, 11)]   // chevauche le début de [10, 13)
    [InlineData(14, 16)]  // chevauche la fin de [13, 15)
    [InlineData(5, 20)]   // englobe
    public async Task Create_refuses_overlap_with_an_occupying_reservation(int checkInDay, int checkOutDay)
    {
        var result = await CreateAsync(SeedIds.Room103, D(2027, 1, checkInDay), D(2027, 1, checkOutDay));

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(ReservationError.RoomUnavailable);
    }

    [Fact]
    public async Task Create_accepts_stays_contiguous_to_existing_reservations()
    {
        // Seed 103 : [10, 13) et [13, 15). Départ le 10 et arrivée le 15 ne chevauchent pas.
        var before = await CreateAsync(SeedIds.Room103, D(2027, 1, 8), D(2027, 1, 10));
        var after = await CreateAsync(SeedIds.Room103, D(2027, 1, 15), D(2027, 1, 17));

        before.Succeeded.Should().BeTrue();
        after.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(ReservationStatus.Cancelled, 5)]
    [InlineData(ReservationStatus.CheckedOut, 6)]
    [InlineData(ReservationStatus.NoShow, 7)]
    public async Task Create_ignores_non_occupying_reservations(ReservationStatus status, int month)
    {
        await _fixture.InsertReservationAsync(
            ReservationReference.Format(1999, month), SeedIds.Room201, D(2030, month, 1), D(2030, month, 5), status);

        var result = await CreateAsync(SeedIds.Room201, D(2030, month, 1), D(2030, month, 5));

        result.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(ReservationStatus.Pending, 5)]
    [InlineData(ReservationStatus.Confirmed, 6)]
    [InlineData(ReservationStatus.CheckedIn, 7)]
    public async Task Create_refuses_overlap_with_each_occupying_status(ReservationStatus status, int month)
    {
        await _fixture.InsertReservationAsync(
            ReservationReference.Format(1998, month), SeedIds.Room202, D(2030, month, 1), D(2030, month, 5), status);

        var result = await CreateAsync(SeedIds.Room202, D(2030, month, 4), D(2030, month, 8));

        result.Error.Should().Be(ReservationError.RoomUnavailable);
    }

    [Fact]
    public async Task Create_refuses_overlap_with_a_room_block()
    {
        // Seed 302 : blocage [2027-01-05, 2027-01-20).
        var result = await CreateAsync(SeedIds.Room302, D(2027, 1, 19), D(2027, 1, 21));

        result.Error.Should().Be(ReservationError.RoomUnavailable);
    }

    [Fact]
    public async Task Create_accepts_stays_contiguous_to_a_room_block()
    {
        var before = await CreateAsync(SeedIds.Room302, D(2027, 1, 3), D(2027, 1, 5));
        var after = await CreateAsync(SeedIds.Room302, D(2027, 1, 20), D(2027, 1, 22));

        before.Succeeded.Should().BeTrue();
        after.Succeeded.Should().BeTrue();
    }

    [Theory]
    [InlineData(2, 0)]  // chambre simple : capacité 1
    [InlineData(1, 1)]
    [InlineData(0, 1)]  // aucun adulte
    public async Task Create_refuses_invalid_guest_count(int adults, int children)
    {
        var result = await CreateAsync(SeedIds.Room101, D(2031, 1, 1), D(2031, 1, 2), adults, children);

        result.Error.Should().Be(ReservationError.CapacityExceeded);
    }

    [Theory]
    [InlineData(10, 10)]
    [InlineData(12, 10)]
    public async Task Create_refuses_stay_without_nights(int checkInDay, int checkOutDay)
    {
        var result = await CreateAsync(SeedIds.Room101, D(2031, 2, checkInDay), D(2031, 2, checkOutDay));

        result.Error.Should().Be(ReservationError.InvalidStay);
    }

    [Fact]
    public async Task Create_refuses_unknown_room_and_customer()
    {
        (await CreateAsync(roomId: 99999, D(2031, 3, 1), D(2031, 3, 2)))
            .Error.Should().Be(ReservationError.RoomNotFound);

        (await CreateAsync(SeedIds.Room101, D(2031, 3, 1), D(2031, 3, 2), customerId: 99999))
            .Error.Should().Be(ReservationError.CustomerNotFound);
    }

    [Fact]
    public async Task Create_refuses_inactive_room()
    {
        var roomId = await _fixture.InsertInactiveRoomAsync("R-INACT");

        var result = await CreateAsync(roomId, D(2031, 4, 1), D(2031, 4, 2));

        result.Error.Should().Be(ReservationError.RoomInactive);
    }

    [Fact]
    public async Task Concurrent_creations_on_the_same_room_and_dates_let_exactly_one_succeed()
    {
        const int competitors = 2;
        var checkIn = D(2030, 9, 1);
        var checkOut = D(2030, 9, 4);

        // Chaque transaction attend, après sa vérification de disponibilité, que l'autre ait aussi vérifié :
        // les deux voient la chambre libre avant que l'une n'insère. Une année de création différente par concurrent
        // évite que l'index unique sur Reference ne bloque à lui seul la seconde insertion :
        // seul Serializable empêche alors la double réservation.
        using var gate = new CountdownEvent(competitors);

        var results = await Task.WhenAll(Enumerable.Range(0, competitors).Select(i => Task.Run(async () =>
        {
            await using var db = _fixture.CreateContext();
            var repository = SqlServerDatabaseFixture.CreateRepository(
                db, new FixedTimeProvider(2040 + i), inner => new GatedAvailabilityService(inner, gate));
            return await repository.CreateAsync(new CreateReservationRequest(
                SeedIds.Customer1, SeedIds.Room203, checkIn, checkOut, 1, 0));
        })));

        results.Count(r => r.Succeeded).Should().Be(1);
        results.Single(r => !r.Succeeded).Error.Should().Be(ReservationError.RoomUnavailable);

        await using var verification = _fixture.CreateContext();
        var stored = await verification.Reservations
            .Where(ReservationRules.OverlapsStay(checkIn, checkOut))
            .CountAsync(r => r.RoomId == SeedIds.Room203);
        stored.Should().Be(1);
    }

    [Fact]
    public async Task Concurrent_creations_on_different_rooms_get_distinct_references()
    {
        var rooms = new[] { SeedIds.Room101, SeedIds.Room102, SeedIds.Room201, SeedIds.Room202 };

        var results = await Task.WhenAll(rooms.Select(roomId =>
            Task.Run(() => CreateAsync(roomId, D(2030, 11, 1), D(2030, 11, 3)))));

        results.Should().OnlyContain(r => r.Succeeded);
        results.Select(r => r.Reservation!.Reference).Should().OnlyHaveUniqueItems()
            .And.OnlyContain(reference => Regex.IsMatch(reference, @"^HB-2030-\d{4}$"));
    }
}
