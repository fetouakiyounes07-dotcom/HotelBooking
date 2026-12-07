using System.Globalization;
using System.Net.Mail;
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
/// Envoie l'e-mail de confirmation d'une réservation : relit la réservation et le client en base,
/// compose un message texte (montants figés, jamais recalculés) et réessaie en cas d'erreur.
/// Ne lève jamais d'exception d'envoi, pour qu'un échec n'interrompe pas le traitement suivant.
/// Logs : référence et identifiants uniquement, jamais l'adresse e-mail ni le message d'exception
/// (celui de SmtpFailedRecipientException contient l'adresse du destinataire).
/// </summary>
public sealed class ReservationConfirmationEmailProcessor
{
    /// <summary>Tentatives d'envoi au total pour un même e-mail.</summary>
    public const int MaxAttempts = 3;

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private readonly HotelDbContext _db;
    private readonly IEmailSender _sender;
    private readonly TimeSpan _retryDelay;
    private readonly ILogger<ReservationConfirmationEmailProcessor> _logger;

    public ReservationConfirmationEmailProcessor(
        HotelDbContext db,
        IEmailSender sender,
        IOptions<SmtpOptions> options,
        ILogger<ReservationConfirmationEmailProcessor> logger)
    {
        _db = db;
        _sender = sender;
        _retryDelay = TimeSpan.FromSeconds(options.Value.RetryDelaySeconds);
        _logger = logger;
    }

    /// <summary>Renvoie true si l'e-mail est parti, false s'il n'a pas pu l'être (réservation introuvable ou envoi en échec).</summary>
    public async Task<bool> ProcessAsync(int reservationId, CancellationToken cancellationToken = default)
    {
        var data = await _db.Reservations.AsNoTracking()
            .Where(r => r.Id == reservationId)
            .Select(r => new ReservationEmailData(
                r.Reference,
                r.CustomerId,
                r.Customer.FirstName,
                r.Customer.LastName,
                r.Customer.Email,
                r.Room.Number,
                r.Room.RoomType.Name,
                r.CheckIn,
                r.CheckOut,
                r.Adults,
                r.Children,
                r.Status,
                r.NightlyPrice,
                r.TotalAmount))
            .SingleOrDefaultAsync(cancellationToken);

        if (data is null)
        {
            _logger.LogWarning(
                "E-mail de confirmation non envoyé : réservation {ReservationId} introuvable", reservationId);
            return false;
        }

        var message = Compose(data);

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await _sender.SendAsync(message, cancellationToken);
                _logger.LogInformation(
                    "E-mail de confirmation de la réservation {Reference} envoyé au client {CustomerId} (tentative {Attempt}/{MaxAttempts})",
                    data.Reference, data.CustomerId, attempt, MaxAttempts);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                // L'exception n'est volontairement pas passée au logger : son message peut contenir l'adresse.
                var smtpStatus = ex is SmtpException smtp ? smtp.StatusCode.ToString() : "n/a";

                if (attempt >= MaxAttempts)
                {
                    _logger.LogError(
                        "Échec définitif de l'e-mail de confirmation de la réservation {Reference} pour le client {CustomerId} après {MaxAttempts} tentatives ({ExceptionType}, statut SMTP {SmtpStatus})",
                        data.Reference, data.CustomerId, MaxAttempts, ex.GetType().Name, smtpStatus);
                    return false;
                }

                _logger.LogWarning(
                    "Échec de l'e-mail de confirmation de la réservation {Reference} pour le client {CustomerId}, tentative {Attempt}/{MaxAttempts} ({ExceptionType}, statut SMTP {SmtpStatus})",
                    data.Reference, data.CustomerId, attempt, MaxAttempts, ex.GetType().Name, smtpStatus);
            }

            if (_retryDelay > TimeSpan.Zero)
            {
                await Task.Delay(_retryDelay, cancellationToken);
            }
        }
    }

    private static EmailMessage Compose(ReservationEmailData data)
    {
        var nights = ReservationRules.CountNights(data.CheckIn, data.CheckOut);

        var body = new StringBuilder()
            .AppendLine(French, $"Bonjour {data.FirstName} {data.LastName},")
            .AppendLine()
            .AppendLine("Nous avons bien enregistré votre réservation. En voici le récapitulatif.")
            .AppendLine()
            .AppendLine(French, $"Référence : {data.Reference}")
            .AppendLine(French, $"Statut : {StatusLabel(data.Status)}")
            .AppendLine(French, $"Arrivée : {FormatDate(data.CheckIn)}")
            .AppendLine(French, $"Départ : {FormatDate(data.CheckOut)}")
            .AppendLine(French, $"Durée : {nights} {(nights > 1 ? "nuits" : "nuit")}")
            .AppendLine(French, $"Chambre : {data.RoomNumber} ({data.RoomTypeName})")
            .AppendLine(French, $"Occupants : {Occupants(data.Adults, data.Children)}")
            .AppendLine(French, $"Tarif par nuit : {FormatEuros(data.NightlyPrice)}")
            .AppendLine(French, $"Montant total : {FormatEuros(data.TotalAmount)}")
            .AppendLine()
            .AppendLine("Conservez la référence : elle vous sera demandée pour toute question sur votre séjour.")
            .AppendLine()
            .AppendLine("À bientôt,")
            .AppendLine("L'équipe de réception")
            .ToString();

        return new EmailMessage(data.Email, $"Confirmation de votre réservation {data.Reference}", body);
    }

    private static string FormatDate(DateOnly date) => date.ToString("d MMMM yyyy", French);

    private static string FormatEuros(decimal amount) => amount.ToString("C", French);

    private static string Occupants(int adults, int children)
    {
        var text = adults > 1 ? $"{adults} adultes" : $"{adults} adulte";
        return children switch
        {
            0 => text,
            1 => $"{text}, 1 enfant",
            _ => $"{text}, {children} enfants"
        };
    }

    private static string StatusLabel(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "En attente",
        ReservationStatus.Confirmed => "Confirmée",
        ReservationStatus.CheckedIn => "Séjour en cours",
        ReservationStatus.CheckedOut => "Séjour terminé",
        ReservationStatus.Cancelled => "Annulée",
        ReservationStatus.NoShow => "Non présenté",
        _ => status.ToString()
    };

    private sealed record ReservationEmailData(
        string Reference,
        int CustomerId,
        string FirstName,
        string LastName,
        string Email,
        string RoomNumber,
        string RoomTypeName,
        DateOnly CheckIn,
        DateOnly CheckOut,
        int Adults,
        int Children,
        ReservationStatus Status,
        decimal NightlyPrice,
        decimal TotalAmount);
}
