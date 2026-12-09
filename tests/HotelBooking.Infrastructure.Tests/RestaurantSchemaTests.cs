using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Contraintes du schéma du restaurant (migration AddRestaurant). S'appuie sur le seed : clients 1 à 3,
/// tables 1 à 6 (T1 à T6, actives). Chaque test utilise sa propre date pour rester indépendant.
/// </summary>
public class RestaurantSchemaTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const int TableT3 = 3;
    private static int _sequence;

    private readonly SqlServerDatabaseFixture _fixture;

    public RestaurantSchemaTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static RestaurantBooking Booking(
        int tableId, DateOnly date, TimeOnly start,
        int partySize = 2, RestaurantBookingStatus status = RestaurantBookingStatus.Confirmed)
        => new()
        {
            Reference = RestaurantBookingReference.Format(2027, Interlocked.Increment(ref _sequence)),
            CustomerId = SeedIds.Customer1,
            RestaurantTableId = tableId,
            Date = date,
            StartTime = start,
            PartySize = partySize,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow,
            CancelledAtUtc = status == RestaurantBookingStatus.Cancelled ? DateTime.UtcNow : null
        };

    private async Task InsertAsync(params RestaurantBooking[] bookings)
    {
        await using var db = _fixture.CreateContext();
        foreach (var booking in bookings)
        {
            db.RestaurantBookings.Add(booking);
            await db.SaveChangesAsync();
        }
    }

    [Fact]
    public async Task Seed_contains_six_active_tables_within_capacity_rules()
    {
        await using var db = _fixture.CreateContext();
        // Ids 1 à 6 seulement : d'autres tests de la classe ajoutent des tables.
        var tables = await db.RestaurantTables.Where(t => t.Id <= 6).OrderBy(t => t.Id).ToListAsync();

        tables.Select(t => t.Name).Should().Equal("T1", "T2", "T3", "T4", "T5", "T6");
        tables.Should().OnlyContain(t => t.IsActive && RestaurantRules.IsValidTableCapacity(t.Capacity));
    }

    [Fact]
    public async Task Two_confirmed_bookings_cannot_start_at_the_same_time_on_the_same_table()
    {
        var date = new DateOnly(2027, 3, 1);
        await InsertAsync(Booking(TableT3, date, new TimeOnly(19, 0)));

        var act = () => InsertAsync(Booking(TableT3, date, new TimeOnly(19, 0)));

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task A_cancelled_booking_frees_its_start_time()
    {
        var date = new DateOnly(2027, 3, 2);

        var act = () => InsertAsync(
            Booking(TableT3, date, new TimeOnly(19, 0), status: RestaurantBookingStatus.Cancelled),
            Booking(TableT3, date, new TimeOnly(19, 0)));

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Same_start_time_on_another_table_or_date_is_accepted()
    {
        var date = new DateOnly(2027, 3, 3);

        var act = () => InsertAsync(
            Booking(TableT3, date, new TimeOnly(20, 0)),
            Booking(TableT3 + 1, date, new TimeOnly(20, 0)),
            Booking(TableT3, date.AddDays(1), new TimeOnly(20, 0)));

        await act.Should().NotThrowAsync();
    }

    [Theory]
    [InlineData(11, 30, 0)]   // avant le service
    [InlineData(12, 15, 0)]   // hors grille
    [InlineData(21, 30, 0)]   // finirait après 22:30
    [InlineData(19, 0, 30)]   // secondes
    public async Task Check_constraint_rejects_an_invalid_start_time(int hour, int minute, int second)
    {
        var act = () => InsertAsync(Booking(TableT3, new DateOnly(2027, 3, 10), new TimeOnly(hour, minute, second)));

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task Check_constraint_rejects_a_party_size_out_of_range(int partySize)
    {
        var act = () => InsertAsync(Booking(TableT3, new DateOnly(2027, 3, 11), new TimeOnly(12, 0), partySize));

        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Check_constraint_ties_cancellation_date_to_cancelled_status()
    {
        var confirmedWithDate = Booking(TableT3, new DateOnly(2027, 3, 12), new TimeOnly(12, 0));
        confirmedWithDate.CancelledAtUtc = DateTime.UtcNow;
        var cancelledWithoutDate = Booking(TableT3, new DateOnly(2027, 3, 12), new TimeOnly(14, 0),
            status: RestaurantBookingStatus.Cancelled);
        cancelledWithoutDate.CancelledAtUtc = null;

        await FluentActions.Invoking(() => InsertAsync(confirmedWithDate)).Should().ThrowAsync<DbUpdateException>();
        await FluentActions.Invoking(() => InsertAsync(cancelledWithoutDate)).Should().ThrowAsync<DbUpdateException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public async Task Check_constraint_rejects_a_table_capacity_out_of_range(int capacity)
    {
        await using var db = _fixture.CreateContext();
        db.RestaurantTables.Add(new RestaurantTable { Name = $"Cap{capacity}", Capacity = capacity });

        await FluentActions.Invoking(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Check_constraint_rejects_a_blank_table_name()
    {
        await using var db = _fixture.CreateContext();
        db.RestaurantTables.Add(new RestaurantTable { Name = "   ", Capacity = 2 });

        await FluentActions.Invoking(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Table_names_are_unique()
    {
        await using var db = _fixture.CreateContext();
        db.RestaurantTables.Add(new RestaurantTable { Name = "T1", Capacity = 2 });

        await FluentActions.Invoking(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task References_are_unique()
    {
        var first = Booking(TableT3, new DateOnly(2027, 3, 13), new TimeOnly(12, 0));
        var duplicate = Booking(TableT3, new DateOnly(2027, 3, 13), new TimeOnly(18, 0));
        duplicate.Reference = first.Reference;
        await InsertAsync(first);

        await FluentActions.Invoking(() => InsertAsync(duplicate)).Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task A_table_with_bookings_cannot_be_deleted()
    {
        int tableId;
        await using (var setup = _fixture.CreateContext())
        {
            var table = new RestaurantTable { Name = "À supprimer", Capacity = 4 };
            setup.RestaurantTables.Add(table);
            await setup.SaveChangesAsync();
            tableId = table.Id;
        }

        await InsertAsync(Booking(tableId, new DateOnly(2027, 3, 14), new TimeOnly(12, 0)));

        await using var db = _fixture.CreateContext();
        db.RestaurantTables.Remove(await db.RestaurantTables.SingleAsync(t => t.Id == tableId));

        await FluentActions.Invoking(() => db.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task Staggered_overlap_is_not_caught_by_the_index_but_is_detected_by_OverlapsSlot()
    {
        const int tableT4 = 4;
        var date = new DateOnly(2027, 3, 16);

        // L'index unique filtré ne porte que sur l'heure de début : 19:00 et 20:00 passent en base.
        await InsertAsync(
            Booking(tableT4, date, new TimeOnly(19, 0)),
            Booking(tableT4, date, new TimeOnly(20, 0)));

        // La règle, elle, voit le chevauchement dans les deux sens, en SQL comme en mémoire.
        await using var db = _fixture.CreateContext();
        var onTable = db.RestaurantBookings.Where(b => b.RestaurantTableId == tableT4);

        (await onTable.Where(RestaurantRules.OverlapsSlot(date, new TimeOnly(20, 0))).Select(b => b.StartTime).ToListAsync())
            .Should().Contain(new TimeOnly(19, 0));
        (await onTable.Where(RestaurantRules.OverlapsSlot(date, new TimeOnly(19, 0))).Select(b => b.StartTime).ToListAsync())
            .Should().Contain(new TimeOnly(20, 0));
        RestaurantRules.SlotsOverlap(date, new TimeOnly(19, 0), date, new TimeOnly(20, 0)).Should().BeTrue();
    }

    [Fact]
    public async Task OverlapsSlot_is_translated_by_ef_core()
    {
        var date = new DateOnly(2027, 3, 15);
        await InsertAsync(
            Booking(TableT3, date, new TimeOnly(17, 30)),   // contigu avant
            Booking(TableT3, date, new TimeOnly(20, 0)),    // chevauche
            Booking(TableT3, date, new TimeOnly(20, 30)));  // contigu après

        await using var db = _fixture.CreateContext();
        var overlapping = await db.RestaurantBookings
            .Where(b => b.RestaurantTableId == TableT3)
            .Where(RestaurantRules.OverlapsSlot(date, new TimeOnly(19, 0)))
            .Select(b => b.StartTime)
            .ToListAsync();

        overlapping.Should().Equal(new TimeOnly(20, 0));
    }
}
