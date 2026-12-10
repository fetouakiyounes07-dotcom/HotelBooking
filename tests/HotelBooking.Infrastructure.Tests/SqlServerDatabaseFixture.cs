using HotelBooking.Infrastructure.Email;
using HotelBooking.Application.Abstractions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Availability;
using HotelBooking.Infrastructure.Persistence;
using HotelBooking.Infrastructure.Reservations;
using HotelBooking.Infrastructure.Restaurant;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Base SQL Server jetable HotelBookingTests_{guid}, créée par Migrate() (migrations et seed réels)
/// puis supprimée. Une base par classe de tests.
/// Serveur : localhost\SQLEXPRESS par défaut, ou la variable d'environnement HOTELBOOKING_TEST_SQLSERVER
/// (chaîne de connexion sans base).
/// </summary>
public sealed class SqlServerDatabaseFixture : IAsyncLifetime
{
    public const string ServerEnvironmentVariable = "HOTELBOOKING_TEST_SQLSERVER";
    private const string DefaultServer = @"Server=localhost\SQLEXPRESS;Trusted_Connection=True;TrustServerCertificate=True";

    public SqlServerDatabaseFixture()
    {
        var builder = new SqlConnectionStringBuilder(
            Environment.GetEnvironmentVariable(ServerEnvironmentVariable) ?? DefaultServer)
        {
            InitialCatalog = $"HotelBookingTests_{Guid.NewGuid():N}"
        };
        ConnectionString = builder.ConnectionString;
    }

    public string ConnectionString { get; }

    public HotelDbContext CreateContext()
        => new(new DbContextOptionsBuilder<HotelDbContext>().UseSqlServer(ConnectionString).Options);

    /// <summary>Services câblés comme dans AddInfrastructure : tous sur le même DbContext.</summary>
    /// <param name="decorateAvailability">Permet d'intercaler un décorateur (voir GatedAvailabilityService).</param>
    public static ReservationRepository CreateRepository(
        HotelDbContext db,
        TimeProvider timeProvider,
        Func<IAvailabilityService, IAvailabilityService>? decorateAvailability = null)
    {
        IAvailabilityService availability = new AvailabilityService(db);
        if (decorateAvailability is not null)
        {
            availability = decorateAvailability(availability);
        }

        IReferenceGenerator referenceGenerator = new SqlReferenceGenerator(db);
        return new ReservationRepository(db, availability, referenceGenerator, timeProvider,
            new OutboxWriter(db, timeProvider), NullLogger<ReservationRepository>.Instance);
    }

    /// <summary>Service de réservation du restaurant câblé comme dans AddInfrastructure, sur le même DbContext.</summary>
    /// <param name="logger">Journal à observer (voir CapturingLogger) ; aucun journal par défaut.</param>
    public static RestaurantBookingService CreateRestaurantService(
        HotelDbContext db,
        TimeProvider timeProvider,
        ILogger<RestaurantBookingService>? logger = null)
        => new(db, new RestaurantAvailabilityService(db, timeProvider), new SqlReferenceGenerator(db), timeProvider,
            new OutboxWriter(db, timeProvider), logger ?? NullLogger<RestaurantBookingService>.Instance);

    /// <summary>Insère directement une réservation de table (hors service), par exemple annulée.</summary>
    public async Task<int> InsertRestaurantBookingAsync(
        string reference, int tableId, DateOnly date, TimeOnly start,
        RestaurantBookingStatus status = RestaurantBookingStatus.Confirmed, int customerId = SeedIds.Customer1)
    {
        await using var db = CreateContext();
        var booking = new RestaurantBooking
        {
            Reference = reference,
            CustomerId = customerId,
            RestaurantTableId = tableId,
            Date = date,
            StartTime = start,
            PartySize = 2,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow,
            CancelledAtUtc = status == RestaurantBookingStatus.Cancelled ? DateTime.UtcNow : null
        };
        db.RestaurantBookings.Add(booking);
        await db.SaveChangesAsync();
        return booking.Id;
    }

    /// <summary>Insère directement une réservation (hors service), par exemple avec un statut non occupant.</summary>
    public async Task<int> InsertReservationAsync(
        string reference, int roomId, DateOnly checkIn, DateOnly checkOut, ReservationStatus status)
    {
        await using var db = CreateContext();
        var reservation = new Reservation
        {
            Reference = reference,
            CustomerId = SeedIds.Customer1,
            RoomId = roomId,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Adults = 1,
            Children = 0,
            Status = status,
            NightlyPrice = 100m,
            TotalAmount = 100m * (checkOut.DayNumber - checkIn.DayNumber),
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        return reservation.Id;
    }

    public async Task<int> InsertInactiveRoomAsync(string number)
    {
        await using var db = CreateContext();
        var room = new Room { Number = number, Floor = 9, RoomTypeId = SeedIds.RoomTypeSimple, IsActive = false };
        db.Rooms.Add(room);
        await db.SaveChangesAsync();
        return room.Id;
    }

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync()
    {
        SqlConnection.ClearAllPools();
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }
}

/// <summary>Identifiants du seed de la migration (voir les configurations EF).</summary>
public static class SeedIds
{
    public const int Customer1 = 1;
    public const int Customer2 = 2;
    public const int Customer3 = 3;

    public const int RoomTypeSimple = 1;  // capacité 1, 75 €
    public const int RoomTypeDouble = 2;  // capacité 2, 110 €
    public const int RoomTypeSuite = 3;   // capacité 4, 220 €

    public const int Room101 = 1;
    public const int Room102 = 2;
    public const int Room103 = 3;  // réservations seed : [2027-01-10, 13) Confirmed, [2027-01-13, 15) Pending
    public const int Room201 = 4;
    public const int Room202 = 5;
    public const int Room203 = 6;
    public const int Room301 = 7;  // réservation seed : [2027-02-01, 05) Confirmed
    public const int Room302 = 8;  // blocage seed : [2027-01-05, 20)

    public const int TableT1 = 1;  // 2 couverts
    public const int TableT2 = 2;  // 2 couverts
    public const int TableT3 = 3;  // 4 couverts
    public const int TableT4 = 4;  // 4 couverts
    public const int TableT5 = 5;  // 6 couverts
    public const int TableT6 = 6;  // 8 couverts
}

/// <summary>
/// Horloge figée, pour maîtriser l'année de la référence et l'heure locale de l'hôtel.
/// Fuseau local UTC : l'heure locale vaut l'heure UTC, quel que soit le fuseau du poste qui lance les tests.
/// </summary>
public sealed class FixedTimeProvider : TimeProvider
{
    private readonly DateTimeOffset _utcNow;

    public FixedTimeProvider(int year, int month = 6, int day = 15, int hour = 12, int minute = 0)
    {
        _utcNow = new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero);
    }

    public override DateTimeOffset GetUtcNow() => _utcNow;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
