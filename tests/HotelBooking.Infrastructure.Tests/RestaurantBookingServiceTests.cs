using System.Data;
using System.Diagnostics;
using System.Globalization;
using FluentAssertions;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Reservations;
using HotelBooking.Infrastructure.Restaurant;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Réservation, annulation et historique des tables (RestaurantBookingService), sur SQL Server.
/// S'appuie sur le seed : clients 1 à 3, tables T1 à T6 (2, 2, 4, 4, 6, 8 couverts).
/// Chaque test utilise sa propre année (créneaux et références RB) pour rester indépendant.
/// </summary>
public class RestaurantBookingServiceTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public RestaurantBookingServiceTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static TimeOnly T(string time) => TimeOnly.Parse(time, CultureInfo.InvariantCulture);

    /// <summary>1er juillet de l'année : l'horloge par défaut (15 juin à midi) le place dans le futur.</summary>
    private static DateOnly July1(int year) => new(year, 7, 1);

    private async Task<CreateRestaurantBookingResult> BookAsync(
        int year, string start, int partySize, int? tableId = null, string? notes = null,
        FixedTimeProvider? clock = null, int customerId = SeedIds.Customer1)
    {
        await using var db = _fixture.CreateContext();
        var service = SqlServerDatabaseFixture.CreateRestaurantService(db, clock ?? new FixedTimeProvider(year));
        return await service.BookAsync(new CreateRestaurantBookingRequest(
            customerId, July1(year), T(start), partySize, notes, tableId));
    }

    private async Task<CancelRestaurantBookingResult> CancelAsync(
        int bookingId, int customerId, FixedTimeProvider clock)
    {
        await using var db = _fixture.CreateContext();
        return await SqlServerDatabaseFixture.CreateRestaurantService(db, clock).CancelAsync(bookingId, customerId);
    }

    /// <summary>Résultat d'une réservation concurrente : résultat métier, ou exception si l'appel a levé.</summary>
    private sealed record Outcome(CreateRestaurantBookingResult? Result, Exception? Exception);

    /// <summary>Réservations lancées en parallèle, chacune sur son propre DbContext ; les exceptions sont capturées.</summary>
    private async Task<Outcome[]> BookConcurrentlyAsync(DateOnly date, params (string Start, int? TableId)[] requests)
        => await Task.WhenAll(requests.Select(request => Task.Run(async () =>
        {
            try
            {
                await using var db = _fixture.CreateContext();
                var service = SqlServerDatabaseFixture.CreateRestaurantService(db, new FixedTimeProvider(date.Year));
                return new Outcome(await service.BookAsync(new CreateRestaurantBookingRequest(
                    SeedIds.Customer1, date, T(request.Start), 2, null, request.TableId)), null);
            }
            catch (Exception ex)
            {
                return new Outcome(null, ex);
            }
        })));

    private async Task<int> CountOccupyingAsync(int tableId, DateOnly date)
    {
        await using var db = _fixture.CreateContext();
        return await db.RestaurantBookings.CountAsync(b =>
            b.RestaurantTableId == tableId && b.Date == date && b.Status == RestaurantBookingStatus.Confirmed);
    }

    // ---- Réservation ----

    [Fact]
    public async Task Book_assigns_the_smallest_free_table_then_by_name_with_an_RB_reference()
    {
        var first = await BookAsync(2071, "19:00", 3, notes: "  Anniversaire  ");
        var second = await BookAsync(2071, "19:00", 3);

        first.Succeeded.Should().BeTrue();
        first.Booking!.Reference.Should().Be("RB-2071-0001");
        first.Booking.TableId.Should().Be(SeedIds.TableT3);
        first.Booking.TableName.Should().Be("T3");
        first.Booking.Status.Should().Be(RestaurantBookingStatus.Confirmed);
        first.Booking.Notes.Should().Be("Anniversaire");
        first.Booking.CreatedAtUtc.Should().Be(new DateTime(2071, 6, 15, 12, 0, 0, DateTimeKind.Utc));
        first.Booking.CancelledAtUtc.Should().BeNull();

        second.Booking!.Reference.Should().Be("RB-2071-0002");
        second.Booking.TableId.Should().Be(SeedIds.TableT4);
    }

    [Fact]
    public async Task Book_refuses_when_every_large_enough_table_is_taken()
    {
        (await BookAsync(2072, "19:00", 7)).Booking!.TableId.Should().Be(SeedIds.TableT6);

        var result = await BookAsync(2072, "20:00", 7);

        result.Error.Should().Be(RestaurantBookingError.NoTableAvailable);
    }

    [Fact]
    public async Task Book_refuses_a_party_larger_than_every_active_table()
    {
        // Plus grande table du seed : T6, 8 couverts. Réunir des tables n'est pas prévu.
        var result = await BookAsync(2086, "19:00", 9);

        result.Succeeded.Should().BeFalse();
        result.Error.Should().Be(RestaurantBookingError.NoTableLargeEnough);
    }

    [Theory]
    [InlineData(2093, "19:00,19:00,19:00,19:00,19:00")]   // même créneau
    [InlineData(2094, "19:00,19:00,19:30,20:00,20:00")]   // créneaux décalés, tous chevauchants deux à deux
    public async Task Concurrent_overlapping_bookings_on_one_table_keep_one_and_refuse_the_others_cleanly(int year, string starts)
    {
        var date = July1(year);

        var outcomes = await BookConcurrentlyAsync(date,
            starts.Split(',').Select(start => (start, (int?)SeedIds.TableT5)).ToArray());

        // Aucune exception : chaque concurrent reçoit un résultat métier.
        outcomes.Select(o => o.Exception).Should().AllSatisfy(ex => ex.Should().BeNull());
        outcomes.Count(o => o.Result!.Succeeded).Should().Be(1);
        outcomes.Where(o => !o.Result!.Succeeded).Select(o => o.Result!.Error)
            .Should().OnlyContain(error => error == RestaurantBookingError.TableUnavailable)
            .And.HaveCount(outcomes.Length - 1);

        // Invariant en base : aucune paire de réservations actives qui se chevauchent sur la table.
        await using var db = _fixture.CreateContext();
        var active = await db.RestaurantBookings
            .Where(b => b.RestaurantTableId == SeedIds.TableT5 && b.Date == date && b.Status == RestaurantBookingStatus.Confirmed)
            .Select(b => b.StartTime)
            .ToListAsync();
        active.Should().HaveCount(1);
        active.SelectMany((a, i) => active.Skip(i + 1), (a, b) => RestaurantRules.SlotsOverlap(date, a, date, b))
            .Should().NotContain(true);
    }

    [Fact]
    public async Task Booking_20_00_after_19_00_on_the_same_table_is_refused_but_20_30_is_accepted()
    {
        (await BookAsync(2074, "19:00", 2, SeedIds.TableT5)).Succeeded.Should().BeTrue();

        (await BookAsync(2074, "20:00", 2, SeedIds.TableT5)).Error.Should().Be(RestaurantBookingError.TableUnavailable);
        (await BookAsync(2074, "20:30", 2, SeedIds.TableT5)).Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task Book_refuses_a_party_larger_than_the_chosen_table()
        => (await BookAsync(2076, "19:00", 3, SeedIds.TableT1)).Error.Should().Be(RestaurantBookingError.CapacityExceeded);

    [Fact]
    public async Task Book_refuses_an_inactive_table()
    {
        int tableId;
        await using (var db = _fixture.CreateContext())
        {
            var table = new RestaurantTable { Name = "Salon fermé", Capacity = 4, IsActive = false };
            db.RestaurantTables.Add(table);
            await db.SaveChangesAsync();
            tableId = table.Id;
        }

        (await BookAsync(2077, "19:00", 2, tableId)).Error.Should().Be(RestaurantBookingError.TableInactive);
    }

    [Fact]
    public async Task Book_refuses_a_slot_already_started_at_the_hotel()
    {
        var clock = new FixedTimeProvider(2078, 7, 1, 19, 0);

        (await BookAsync(2078, "19:00", 2, clock: clock)).Error.Should().Be(RestaurantBookingError.SlotInPast);
        (await BookAsync(2078, "19:30", 2, clock: clock)).Succeeded.Should().BeTrue();
    }

    [Fact]
    public async Task Book_refuses_notes_that_are_too_long()
        => (await BookAsync(2079, "19:00", 2, notes: new string('x', RestaurantRules.MaxNotesLength + 1)))
            .Error.Should().Be(RestaurantBookingError.InvalidNotes);

    [Fact]
    public async Task Book_throws_when_another_connection_holds_the_booking_lock_beyond_the_timeout_and_logs_only_identifiers()
    {
        const string notes = "Allergie aux fruits à coque";
        var date = July1(2087);

        // Une autre connexion prend le verrou applicatif et le garde jusqu'à la fin du test (plus de 5 s).
        await using var holder = new SqlConnection(_fixture.ConnectionString);
        await holder.OpenAsync();
        await using var holding = (SqlTransaction)await holder.BeginTransactionAsync();
        await using (var take = holder.CreateCommand())
        {
            take.Transaction = holding;
            take.CommandText = "DECLARE @result int; "
                + "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 0; "
                + "SELECT @result;";
            take.Parameters.Add(new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = RestaurantBookingService.LockResource });
            ((int)(await take.ExecuteScalarAsync())!).Should().Be(0, "le verrou doit être libre au départ");
        }

        var logger = new CapturingLogger<RestaurantBookingService>();
        var stopwatch = Stopwatch.StartNew();
        await using (var db = _fixture.CreateContext())
        {
            var service = SqlServerDatabaseFixture.CreateRestaurantService(db, new FixedTimeProvider(2087), logger);

            var book = () => service.BookAsync(new CreateRestaurantBookingRequest(
                SeedIds.Customer1, date, T("19:00"), 2, notes, SeedIds.TableT5));

            (await book.Should().ThrowAsync<RestaurantBookingLockTimeoutException>())
                .Which.TimeoutMilliseconds.Should().Be(RestaurantBookingService.LockTimeoutMilliseconds);
        }

        stopwatch.Elapsed.Should().BeGreaterThan(TimeSpan.FromMilliseconds(RestaurantBookingService.LockTimeoutMilliseconds * 0.9));
        await holding.RollbackAsync();

        // Journal : une seule erreur, avec uniquement des identifiants et des valeurs techniques.
        var error = logger.Entries.Should().ContainSingle(e => e.Level == LogLevel.Error).Which;
        error.Properties.Keys.Should().BeEquivalentTo(
            "LockResource", "LockResult", "LockTimeoutMs", "Operation", "TableId", "BookingId", "{OriginalFormat}");
        error.Properties["LockResult"].Should().Be(-1);
        error.Properties["TableId"].Should().Be(SeedIds.TableT5);
        error.Properties["BookingId"].Should().BeNull();
        logger.Entries.Should().NotContain(e => e.Message.Contains(notes) || e.Properties.ContainsKey("CustomerId"));

        // Rien n'a été écrit.
        await using var verification = _fixture.CreateContext();
        (await verification.RestaurantBookings.AnyAsync(b => b.Date == date)).Should().BeFalse();
    }

    // ---- Annulation ----

    [Fact]
    public async Task Cancel_exactly_two_hours_before_keeps_the_row_as_cancelled()
    {
        var booked = await BookAsync(2080, "19:00", 2);
        var clock = new FixedTimeProvider(2080, 7, 1, 17, 0);

        var result = await CancelAsync(booked.Booking!.Id, SeedIds.Customer1, clock);

        result.Succeeded.Should().BeTrue();
        result.CancelledAtUtc.Should().Be(new DateTime(2080, 7, 1, 17, 0, 0, DateTimeKind.Utc));

        await using var db = _fixture.CreateContext();
        var stored = await db.RestaurantBookings.SingleAsync(b => b.Id == booked.Booking.Id);
        stored.Status.Should().Be(RestaurantBookingStatus.Cancelled);
        stored.CancelledAtUtc.Should().Be(result.CancelledAtUtc);
    }

    [Fact]
    public async Task Cancel_less_than_two_hours_before_is_refused()
    {
        var booked = await BookAsync(2081, "19:00", 2);
        var clock = new FixedTimeProvider(2081, 7, 1, 17, 1);

        var result = await CancelAsync(booked.Booking!.Id, SeedIds.Customer1, clock);

        result.Error.Should().Be(CancelRestaurantBookingError.DeadlinePassed);
        await using var db = _fixture.CreateContext();
        (await db.RestaurantBookings.SingleAsync(b => b.Id == booked.Booking.Id))
            .Status.Should().Be(RestaurantBookingStatus.Confirmed);
    }

    [Fact]
    public async Task Cancelling_frees_the_slot_for_a_new_booking()
    {
        var booked = await BookAsync(2082, "19:00", 2, SeedIds.TableT5);
        (await CancelAsync(booked.Booking!.Id, SeedIds.Customer1, new FixedTimeProvider(2082))).Succeeded.Should().BeTrue();

        var rebooked = await BookAsync(2082, "19:00", 2, SeedIds.TableT5);

        rebooked.Succeeded.Should().BeTrue();
        await using var db = _fixture.CreateContext();
        (await db.RestaurantBookings.CountAsync(b => b.RestaurantTableId == SeedIds.TableT5 && b.Date == July1(2082)))
            .Should().Be(2);
    }

    [Fact]
    public async Task Cancel_refuses_another_customers_booking_and_a_second_cancellation()
    {
        var booked = await BookAsync(2073, "19:00", 2);
        var clock = new FixedTimeProvider(2073);

        (await CancelAsync(booked.Booking!.Id, SeedIds.Customer2, clock)).Error.Should().Be(CancelRestaurantBookingError.NotFound);
        (await CancelAsync(booked.Booking.Id, SeedIds.Customer1, clock)).Succeeded.Should().BeTrue();
        (await CancelAsync(booked.Booking.Id, SeedIds.Customer1, clock)).Error.Should().Be(CancelRestaurantBookingError.NotCancellable);
    }

    // ---- Références et historique ----

    [Fact]
    public async Task Concurrent_bookings_on_different_tables_all_succeed_with_distinct_RB_references()
    {
        var date = July1(2075);
        var tables = new[] { SeedIds.TableT1, SeedIds.TableT2, SeedIds.TableT3, SeedIds.TableT4, SeedIds.TableT5 };

        var outcomes = await BookConcurrentlyAsync(date, tables.Select(t => ("19:00", (int?)t)).ToArray());

        outcomes.Select(o => o.Exception).Should().AllSatisfy(ex => ex.Should().BeNull());
        outcomes.Should().OnlyContain(o => o.Result!.Succeeded);
        outcomes.Select(o => o.Result!.Booking!.TableId).Should().BeEquivalentTo(tables);
        outcomes.Select(o => o.Result!.Booking!.Reference).Should().BeEquivalentTo(
            Enumerable.Range(1, tables.Length).Select(n => RestaurantBookingReference.Format(2075, n)));

        // Compteurs séparés : les références RB n'ont pas consommé de numéro HB.
        await using var db = _fixture.CreateContext();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        (await new SqlReferenceGenerator(db).NextAsync(2075)).Should().Be("HB-2075-0001");
    }

    [Fact]
    public async Task GetByCustomer_returns_only_their_bookings_most_recent_first_paged_on_the_server()
    {
        var date = July1(2084);
        var older = await _fixture.InsertRestaurantBookingAsync("RB-2084-0001", SeedIds.TableT1, date, T("12:00"), customerId: SeedIds.Customer2);
        var middle = await _fixture.InsertRestaurantBookingAsync("RB-2084-0002", SeedIds.TableT1, date, T("19:00"), customerId: SeedIds.Customer2);
        var latest = await _fixture.InsertRestaurantBookingAsync("RB-2084-0003", SeedIds.TableT1, date.AddDays(1), T("12:00"), customerId: SeedIds.Customer2);
        await _fixture.InsertRestaurantBookingAsync("RB-2084-0004", SeedIds.TableT2, date, T("19:00"), customerId: SeedIds.Customer3);

        await using var db = _fixture.CreateContext();
        var service = SqlServerDatabaseFixture.CreateRestaurantService(db, new FixedTimeProvider(2084));
        var page1 = await service.GetByCustomerAsync(SeedIds.Customer2, 1, 2);
        var page2 = await service.GetByCustomerAsync(SeedIds.Customer2, 2, 2);

        page1.TotalCount.Should().Be(3);
        page1.Items.Select(b => b.Id).Should().Equal(latest, middle);
        page2.Items.Select(b => b.Id).Should().Equal(older);
        page1.Items.Should().OnlyContain(b => b.CustomerId == SeedIds.Customer2 && b.TableName == "T1");
    }
}
