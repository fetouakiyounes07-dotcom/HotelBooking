using System.Globalization;
using System.Text;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HotelBooking.Infrastructure.Email;

/// <summary>
/// E-mail au client après la réservation ou l'annulation d'une table : relit la réservation en base, vérifie que son
/// statut correspond toujours à l'événement (rien n'est envoyé sinon), compose un message texte et réessaie en cas
/// d'erreur (EmailDelivery). Ne lève jamais d'exception d'envoi.
/// Les précisions du client ne figurent ni dans l'e-mail ni dans les journaux.
/// Logs : identifiants uniquement, jamais l'adresse e-mail, le téléphone ni les précisions.
/// </summary>
public sealed class RestaurantBookingEmailProcessor
{
    public const string ConfirmedSubjectPrefix = "Votre table est réservée";
    public const string CancelledSubjectPrefix = "Votre réservation de table est annulée";

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly HotelDbContext _db;
    private readonly IEmailSender _sender;
    private readonly TimeSpan _retryDelay;
    private readonly ILogger<RestaurantBookingEmailProcessor> _logger;

    public RestaurantBookingEmailProcessor(
        HotelDbContext db,
        IEmailSender sender,
        IOptions<SmtpOptions> options,
        ILogger<RestaurantBookingEmailProcessor> logger)
    {
        _db = db;
        _sender = sender;
        _retryDelay = TimeSpan.FromSeconds(options.Value.RetryDelaySeconds);
        _logger = logger;
    }

    /// <summary>
    /// <paramref name="kind"/> : RestaurantBookingConfirmed ou RestaurantBookingCancelled. Renvoie true si l'e-mail est
    /// parti, false sinon (réservation introuvable, statut qui ne correspond plus, envoi en échec).
    /// </summary>
    public async Task<bool> ProcessAsync(int bookingId, EmailJobKind kind, CancellationToken cancellationToken = default)
    {
        var expectedStatus = kind switch
        {
            EmailJobKind.RestaurantBookingConfirmed => RestaurantBookingStatus.Confirmed,
            EmailJobKind.RestaurantBookingCancelled => RestaurantBookingStatus.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Type d'e-mail sans rapport avec une réservation de table.")
        };

        var data = await _db.RestaurantBookings.AsNoTracking()
            .Where(b => b.Id == bookingId)
            .Select(b => new RestaurantEmailData(
                b.CustomerId,
                b.Customer.FirstName,
                b.Customer.LastName,
                b.Customer.Email,
                b.Reference,
                b.Date,
                b.StartTime,
                b.PartySize,
                b.Status))
            .SingleOrDefaultAsync(cancellationToken);

        if (data is null)
        {
            _logger.LogWarning(
                "E-mail du restaurant ({EmailJobKind}) non envoyé : réservation de table {BookingId} introuvable",
                kind, bookingId);
            return false;
        }

        if (data.Status != expectedStatus)
        {
            _logger.LogInformation(
                "E-mail du restaurant ({EmailJobKind}) non envoyé : la réservation de table {BookingId} est au statut {Status}",
                kind, bookingId, data.Status);
            return false;
        }

        var message = Compose(data);

        var sent = await EmailDelivery.SendWithRetriesAsync(_sender, message, _retryDelay, failure =>
        {
            if (failure.IsFinal)
            {
                _logger.LogError(
                    "Échec définitif de l'e-mail du restaurant ({EmailJobKind}) de la réservation de table {BookingId} pour le client {CustomerId} après {MaxAttempts} tentatives ({ExceptionType}, statut SMTP {SmtpStatus})",
                    kind, bookingId, data.CustomerId, EmailDelivery.MaxAttempts, failure.ExceptionType, failure.SmtpStatus);
            }
            else
            {
                _logger.LogWarning(
                    "Échec de l'e-mail du restaurant ({EmailJobKind}) de la réservation de table {BookingId} pour le client {CustomerId}, tentative {Attempt}/{MaxAttempts} ({ExceptionType}, statut SMTP {SmtpStatus})",
                    kind, bookingId, data.CustomerId, failure.Attempt, EmailDelivery.MaxAttempts, failure.ExceptionType, failure.SmtpStatus);
            }
        }, cancellationToken);

        if (sent)
        {
            _logger.LogInformation(
                "E-mail du restaurant ({EmailJobKind}) de la réservation de table {BookingId} envoyé au client {CustomerId}",
                kind, bookingId, data.CustomerId);
        }

        return sent;
    }

    private static EmailMessage Compose(RestaurantEmailData data)
    {
        var confirmed = data.Status == RestaurantBookingStatus.Confirmed;
        var persons = data.PartySize > 1 ? "personnes" : "personne";

        var body = new StringBuilder()
            .AppendLine(French, $"Bonjour {data.FirstName} {data.LastName},")
            .AppendLine()
            .AppendLine(confirmed
                ? "Votre table est réservée. Nous serons heureux de vous accueillir."
                : "Votre réservation de table est bien annulée.")
            .AppendLine()
            .AppendLine(French, $"Référence : {data.Reference}")
            .AppendLine(French, $"Date : {data.Date.ToString("d MMMM yyyy", French)}")
            .AppendLine(French, $"Heure : {data.StartTime.ToString("HH:mm", French)}")
            .AppendLine(French, $"Nombre de personnes : {data.PartySize} {persons}")
            .AppendLine();

        if (confirmed)
        {
            body.AppendLine(French,
                    $"La table vous est réservée pour {RestaurantRules.SlotDurationMinutes} minutes.")
                .AppendLine(French,
                    $"Vous pouvez annuler en ligne jusqu'à {RestaurantRules.CancellationNoticeHours} heures avant l'heure prévue.");
        }
        else
        {
            body.AppendLine("Vous pouvez réserver une autre table à tout moment sur notre site.");
        }

        body.AppendLine()
            .AppendLine("À bientôt,")
            .AppendLine("L'équipe du restaurant");

        var subject = confirmed
            ? $"{ConfirmedSubjectPrefix} ({data.Reference})"
            : $"{CancelledSubjectPrefix} ({data.Reference})";

        return new EmailMessage(data.Email, subject, body.ToString());
    }

    private sealed record RestaurantEmailData(
        int CustomerId,
        string FirstName,
        string LastName,
        string Email,
        string Reference,
        DateOnly Date,
        TimeOnly StartTime,
        int PartySize,
        RestaurantBookingStatus Status);
}
