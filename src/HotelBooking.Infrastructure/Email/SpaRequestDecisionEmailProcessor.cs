using System.Globalization;
using System.Text;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HotelBooking.Infrastructure.Email;

/// <summary>
/// E-mail au client après la décision du spa sur sa demande de soin : relit la demande en base, vérifie que son
/// statut correspond toujours à la décision (rien n'est envoyé pour une demande annulée ou décidée autrement),
/// compose un message texte et réessaie en cas d'erreur (EmailDelivery). Ne lève jamais d'exception d'envoi.
/// Logs : identifiants uniquement, jamais l'adresse e-mail ni le motif de refus.
/// </summary>
public sealed class SpaRequestDecisionEmailProcessor
{
    public const string ConfirmedSubject = "Votre demande de soin est confirmée";
    public const string DeclinedSubject = "Votre demande de soin n'a pas pu être acceptée";

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly HotelDbContext _db;
    private readonly IEmailSender _sender;
    private readonly TimeSpan _retryDelay;
    private readonly ILogger<SpaRequestDecisionEmailProcessor> _logger;

    public SpaRequestDecisionEmailProcessor(
        HotelDbContext db,
        IEmailSender sender,
        IOptions<SmtpOptions> options,
        ILogger<SpaRequestDecisionEmailProcessor> logger)
    {
        _db = db;
        _sender = sender;
        _retryDelay = TimeSpan.FromSeconds(options.Value.RetryDelaySeconds);
        _logger = logger;
    }

    /// <summary>
    /// <paramref name="kind"/> : SpaRequestConfirmed ou SpaRequestDeclined. Renvoie true si l'e-mail est parti,
    /// false sinon (demande introuvable, statut qui ne correspond plus, envoi en échec).
    /// </summary>
    public async Task<bool> ProcessAsync(int requestId, EmailJobKind kind, CancellationToken cancellationToken = default)
    {
        var expectedStatus = kind switch
        {
            EmailJobKind.SpaRequestConfirmed => SpaRequestStatus.Confirmed,
            EmailJobKind.SpaRequestDeclined => SpaRequestStatus.Declined,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Type d'e-mail sans rapport avec une demande de soin.")
        };

        var data = await _db.SpaBookingRequests.AsNoTracking()
            .Where(r => r.Id == requestId)
            .Select(r => new SpaDecisionEmailData(
                r.CustomerId,
                r.Customer.FirstName,
                r.Customer.LastName,
                r.Customer.Email,
                r.SpaService.Name,
                r.RequestedDate,
                r.RequestedTime,
                r.Status,
                r.DeclineReason))
            .SingleOrDefaultAsync(cancellationToken);

        if (data is null)
        {
            _logger.LogWarning(
                "E-mail de décision non envoyé : demande de soin {SpaBookingRequestId} introuvable", requestId);
            return false;
        }

        if (data.Status != expectedStatus)
        {
            _logger.LogInformation(
                "E-mail de décision ({EmailJobKind}) non envoyé : la demande de soin {SpaBookingRequestId} est au statut {Status}",
                kind, requestId, data.Status);
            return false;
        }

        var message = Compose(data);

        var sent = await EmailDelivery.SendWithRetriesAsync(_sender, message, _retryDelay, failure =>
        {
            if (failure.IsFinal)
            {
                _logger.LogError(
                    "Échec définitif de l'e-mail de décision ({EmailJobKind}) de la demande de soin {SpaBookingRequestId} pour le client {CustomerId} après {MaxAttempts} tentatives ({ExceptionType}, statut SMTP {SmtpStatus})",
                    kind, requestId, data.CustomerId, EmailDelivery.MaxAttempts, failure.ExceptionType, failure.SmtpStatus);
            }
            else
            {
                _logger.LogWarning(
                    "Échec de l'e-mail de décision ({EmailJobKind}) de la demande de soin {SpaBookingRequestId} pour le client {CustomerId}, tentative {Attempt}/{MaxAttempts} ({ExceptionType}, statut SMTP {SmtpStatus})",
                    kind, requestId, data.CustomerId, failure.Attempt, EmailDelivery.MaxAttempts, failure.ExceptionType, failure.SmtpStatus);
            }
        }, cancellationToken);

        if (sent)
        {
            _logger.LogInformation(
                "E-mail de décision ({EmailJobKind}) de la demande de soin {SpaBookingRequestId} envoyé au client {CustomerId}",
                kind, requestId, data.CustomerId);
        }

        return sent;
    }

    private static EmailMessage Compose(SpaDecisionEmailData data)
    {
        var confirmed = data.Status == SpaRequestStatus.Confirmed;

        var body = new StringBuilder()
            .AppendLine(French, $"Bonjour {data.FirstName} {data.LastName},")
            .AppendLine()
            .AppendLine(confirmed
                ? "Nous avons le plaisir de confirmer votre demande de soin."
                : "Nous sommes désolés : votre demande de soin n'a pas pu être acceptée.")
            .AppendLine()
            .AppendLine(French, $"Soin : {data.ServiceName}")
            .AppendLine(French, $"Date : {data.RequestedDate.ToString("d MMMM yyyy", French)}")
            .AppendLine(French, $"Heure : {data.RequestedTime.ToString("HH:mm", French)}");

        if (!confirmed && data.DeclineReason is not null)
        {
            body.AppendLine(French, $"Motif : {data.DeclineReason}");
        }

        body.AppendLine()
            .AppendLine(confirmed
                ? "Merci de vous présenter à l'accueil du spa quelques minutes avant l'heure prévue."
                : "N'hésitez pas à envoyer une nouvelle demande pour une autre date ou un autre horaire.")
            .AppendLine()
            .AppendLine("À bientôt,")
            .AppendLine("L'équipe du spa");

        return new EmailMessage(data.Email, confirmed ? ConfirmedSubject : DeclinedSubject, body.ToString());
    }

    private sealed record SpaDecisionEmailData(
        int CustomerId,
        string FirstName,
        string LastName,
        string Email,
        string ServiceName,
        DateOnly RequestedDate,
        TimeOnly RequestedTime,
        SpaRequestStatus Status,
        string? DeclineReason);
}
