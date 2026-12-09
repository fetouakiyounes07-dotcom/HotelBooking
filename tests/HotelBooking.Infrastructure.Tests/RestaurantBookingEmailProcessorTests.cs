using FluentAssertions;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Email;
using Microsoft.Extensions.Options;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// E-mails du restaurant (confirmation et annulation) : contenu relu en base, statut vérifié,
/// et journaux sans adresse, téléphone ni précisions. Chaque test crée son propre client et sa réservation.
/// </summary>
public class RestaurantBookingEmailProcessorTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const string Phone = "+33 6 12 34 56 78";
    private const string Notes = "Allergie aux fruits à coque";

    private static int _nextSequence;

    private readonly SqlServerDatabaseFixture _fixture;

    public RestaurantBookingEmailProcessorTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private RestaurantBookingEmailProcessor CreateProcessor(
        Persistence.HotelDbContext db, IEmailSender sender, CapturingLogger<RestaurantBookingEmailProcessor> logger)
        => new(db, sender,
            Options.Create(new SmtpOptions { Host = "localhost", FromAddress = "test@example.test", RetryDelaySeconds = 0 }),
            logger);

    private async Task<(int BookingId, string Reference, string Email)> InsertBookingAsync(
        RestaurantBookingStatus status, int partySize)
    {
        await using var db = _fixture.CreateContext();
        var reference = $"RB-2097-{Interlocked.Increment(ref _nextSequence):0000}";
        var customer = new Customer
        {
            FirstName = "Alice",
            LastName = "Durand",
            Email = $"mail-{Guid.NewGuid():N}@example.test",
            Phone = Phone,
            CreatedAtUtc = DateTime.UtcNow
        };
        var booking = new RestaurantBooking
        {
            Reference = reference,
            Customer = customer,
            RestaurantTableId = SeedIds.TableT5,
            Date = new DateOnly(2097, 3, 12),
            StartTime = new TimeOnly(20, 0),
            PartySize = partySize,
            Notes = Notes,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow,
            CancelledAtUtc = status == RestaurantBookingStatus.Cancelled ? DateTime.UtcNow : null
        };
        db.RestaurantBookings.Add(booking);
        await db.SaveChangesAsync();
        return (booking.Id, reference, customer.Email);
    }

    private static void LogsContainNoPersonalData(CapturingLogger<RestaurantBookingEmailProcessor> logger, string email)
    {
        logger.Entries.Should().NotBeEmpty();
        foreach (var entry in logger.Entries)
        {
            var text = entry.Message + string.Join(' ', entry.Properties.Values);
            text.Should().NotContain(email).And.NotContain(Phone).And.NotContain(Notes).And.NotContain("Durand");
        }
    }

    [Fact]
    public async Task Confirmation_email_contains_reference_date_time_and_party_size_but_no_notes()
    {
        var (bookingId, reference, email) = await InsertBookingAsync(RestaurantBookingStatus.Confirmed, 4);
        var sender = new RecordingEmailSender();
        var logger = new CapturingLogger<RestaurantBookingEmailProcessor>();

        await using var db = _fixture.CreateContext();
        var sent = await CreateProcessor(db, sender, logger)
            .ProcessAsync(bookingId, EmailJobKind.RestaurantBookingConfirmed);

        sent.Should().BeTrue();
        var message = sender.Sent.Should().ContainSingle().Subject;
        message.To.Should().Be(email);
        message.Subject.Should().Be($"Votre table est réservée ({reference})");
        message.Body.Should().Contain("Bonjour Alice Durand,")
            .And.Contain("Votre table est réservée.")
            .And.Contain($"Référence : {reference}")
            .And.Contain("Date : 12 mars 2097")
            .And.Contain("Heure : 20:00")
            .And.Contain("Nombre de personnes : 4 personnes")
            .And.Contain("jusqu'à 2 heures avant")
            .And.NotContain(Notes)
            .And.NotContain(Phone);
        LogsContainNoPersonalData(logger, email);
    }

    [Fact]
    public async Task Cancellation_email_is_sent_for_a_cancelled_booking()
    {
        var (bookingId, reference, email) = await InsertBookingAsync(RestaurantBookingStatus.Cancelled, 1);
        var sender = new RecordingEmailSender();
        var logger = new CapturingLogger<RestaurantBookingEmailProcessor>();

        await using var db = _fixture.CreateContext();
        var sent = await CreateProcessor(db, sender, logger)
            .ProcessAsync(bookingId, EmailJobKind.RestaurantBookingCancelled);

        sent.Should().BeTrue();
        var message = sender.Sent.Should().ContainSingle().Subject;
        message.To.Should().Be(email);
        message.Subject.Should().Be($"Votre réservation de table est annulée ({reference})");
        message.Body.Should().Contain("Votre réservation de table est bien annulée.")
            .And.Contain($"Référence : {reference}")
            .And.Contain("Nombre de personnes : 1 personne")
            .And.NotContain(Notes);
        LogsContainNoPersonalData(logger, email);
    }

    [Fact]
    public async Task Nothing_is_sent_when_the_status_no_longer_matches()
    {
        // Annulée avant le départ de l'e-mail de confirmation : la confirmation ne part pas.
        var (bookingId, _, email) = await InsertBookingAsync(RestaurantBookingStatus.Cancelled, 2);
        var sender = new RecordingEmailSender();
        var logger = new CapturingLogger<RestaurantBookingEmailProcessor>();

        await using var db = _fixture.CreateContext();
        var sent = await CreateProcessor(db, sender, logger)
            .ProcessAsync(bookingId, EmailJobKind.RestaurantBookingConfirmed);

        sent.Should().BeFalse();
        sender.Attempts.Should().BeEmpty();
        LogsContainNoPersonalData(logger, email);
    }

    /// <summary>Faux expéditeur : enregistre les tentatives et les messages envoyés.</summary>
    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<string> Attempts { get; } = new();
        public List<EmailMessage> Sent { get; } = new();

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Attempts.Add(message.To);
            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
