using System.Net.Mail;
using FluentAssertions;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Email;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// E-mail de confirmation : contenu composé depuis la base, et relances sans interrompre le traitement suivant.
/// Chaque test crée son propre client et ses réservations ; la base est partagée par la classe.
/// </summary>
public class ReservationConfirmationEmailProcessorTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static int _nextReferenceNumber = 7000;

    private readonly SqlServerDatabaseFixture _fixture;

    public ReservationConfirmationEmailProcessorTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private ReservationConfirmationEmailProcessor CreateProcessor(Persistence.HotelDbContext db, IEmailSender sender)
        => new(db, sender,
            Options.Create(new SmtpOptions { Host = "localhost", FromAddress = "test@example.test", RetryDelaySeconds = 0 }),
            NullLogger<ReservationConfirmationEmailProcessor>.Instance);

    private async Task<(int CustomerId, string Email, int ReservationId, string Reference)> InsertReservationAsync(
        DateOnly checkIn, DateOnly checkOut, decimal nightlyPrice, int adults = 2, int children = 1)
    {
        await using var db = _fixture.CreateContext();
        var reference = ReservationReference.Format(1991, Interlocked.Increment(ref _nextReferenceNumber));
        var customer = new Customer
        {
            FirstName = "Alice",
            LastName = "Durand",
            Email = $"mail-{Guid.NewGuid():N}@example.test",
            Phone = "+33 6 00 00 00 00",
            CreatedAtUtc = DateTime.UtcNow
        };
        var reservation = new Reservation
        {
            Reference = reference,
            Customer = customer,
            RoomId = SeedIds.Room301,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Adults = adults,
            Children = children,
            Status = ReservationStatus.Pending,
            NightlyPrice = nightlyPrice,
            // Montant volontairement différent du calcul tarif × nuits : l'e-mail doit reprendre la valeur figée.
            TotalAmount = ReservationRules.ComputeTotal(nightlyPrice, checkIn, checkOut) - 10m,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Reservations.Add(reservation);
        await db.SaveChangesAsync();
        return (customer.Id, customer.Email, reservation.Id, reference);
    }

    [Fact]
    public async Task Sends_a_text_email_with_reference_dates_room_and_frozen_amounts()
    {
        var (_, email, reservationId, reference) =
            await InsertReservationAsync(new DateOnly(2031, 3, 10), new DateOnly(2031, 3, 13), 199.5m);
        var sender = new RecordingEmailSender();

        await using var db = _fixture.CreateContext();
        var sent = await CreateProcessor(db, sender).ProcessAsync(reservationId);

        sent.Should().BeTrue();
        var message = sender.Sent.Should().ContainSingle().Subject;
        message.To.Should().Be(email);
        message.Subject.Should().Be($"Confirmation de votre réservation {reference}");
        message.Body.Should().Contain("Bonjour Alice Durand,")
            .And.Contain($"Référence : {reference}")
            .And.Contain("Arrivée : 10 mars 2031")
            .And.Contain("Départ : 13 mars 2031")
            .And.Contain("Durée : 3 nuits")
            .And.Contain("Chambre : 301 (Suite)")
            .And.Contain("Occupants : 2 adultes, 1 enfant")
            .And.Contain("Statut : En attente");
        // Format monétaire fr-FR (séparateurs insécables selon la plateforme) : on compare sans espaces.
        var compact = new string(message.Body.Where(c => !char.IsWhiteSpace(c)).ToArray());
        compact.Should().Contain("Tarifparnuit:199,50€")
            .And.Contain("Montanttotal:588,50€");
    }

    [Fact]
    public async Task Smtp_failure_is_retried_three_times_then_does_not_stop_the_next_email()
    {
        var failing = await InsertReservationAsync(new DateOnly(2031, 4, 1), new DateOnly(2031, 4, 3), 220m);
        var next = await InsertReservationAsync(new DateOnly(2031, 5, 1), new DateOnly(2031, 5, 2), 220m);
        var sender = new RecordingEmailSender { FailFor = failing.Email };

        bool firstResult;
        await using (var db = _fixture.CreateContext())
        {
            var act = () => CreateProcessor(db, sender).ProcessAsync(failing.ReservationId);
            firstResult = (await act.Should().NotThrowAsync()).Subject;
        }

        bool secondResult;
        await using (var db = _fixture.CreateContext())
        {
            secondResult = await CreateProcessor(db, sender).ProcessAsync(next.ReservationId);
        }

        firstResult.Should().BeFalse();
        sender.Attempts.Count(to => to == failing.Email)
            .Should().Be(ReservationConfirmationEmailProcessor.MaxAttempts);
        secondResult.Should().BeTrue();
        sender.Sent.Should().ContainSingle().Which.Subject.Should().Contain(next.Reference);
    }

    [Fact]
    public async Task Succeeds_when_a_transient_failure_is_followed_by_a_success()
    {
        var reservation = await InsertReservationAsync(new DateOnly(2031, 6, 1), new DateOnly(2031, 6, 2), 75m, 1, 0);
        var sender = new RecordingEmailSender { FailuresBeforeSuccess = 2 };

        await using var db = _fixture.CreateContext();
        var sent = await CreateProcessor(db, sender).ProcessAsync(reservation.ReservationId);

        sent.Should().BeTrue();
        sender.Attempts.Should().HaveCount(3);
        sender.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task Unknown_reservation_sends_nothing_and_does_not_throw()
    {
        var sender = new RecordingEmailSender();

        await using var db = _fixture.CreateContext();
        var sent = await CreateProcessor(db, sender).ProcessAsync(int.MaxValue);

        sent.Should().BeFalse();
        sender.Attempts.Should().BeEmpty();
    }

    /// <summary>Faux expéditeur : enregistre les tentatives et simule des erreurs SMTP.</summary>
    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<string> Attempts { get; } = new();
        public List<EmailMessage> Sent { get; } = new();

        /// <summary>Destinataire pour lequel chaque envoi échoue.</summary>
        public string? FailFor { get; init; }

        /// <summary>Nombre d'échecs à simuler avant le premier succès, tous destinataires confondus.</summary>
        public int FailuresBeforeSuccess { get; set; }

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
        {
            Attempts.Add(message.To);

            if (message.To == FailFor || FailuresBeforeSuccess-- > 0)
            {
                throw new SmtpException(SmtpStatusCode.ServiceNotAvailable, "Serveur SMTP indisponible (simulé).");
            }

            Sent.Add(message);
            return Task.CompletedTask;
        }
    }
}
