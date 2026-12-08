using System.Net.Mail;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Email;

namespace HotelBooking.Infrastructure.Email;

/// <summary>
/// Envoi avec relances, partagé par les processeurs d'e-mails. Ne journalise rien et ne lève pas d'exception
/// d'envoi : l'appelant trace le résultat avec ses propres identifiants (jamais l'adresse ni le message
/// d'exception, celui de SmtpFailedRecipientException contenant l'adresse du destinataire).
/// </summary>
internal static class EmailDelivery
{
    /// <summary>Tentatives d'envoi au total pour un même e-mail.</summary>
    public const int MaxAttempts = 3;

    /// <param name="onFailedAttempt">Appelé après chaque échec : tentative, type d'exception, statut SMTP, échec définitif.</param>
    public static async Task<bool> SendWithRetriesAsync(
        IEmailSender sender,
        EmailMessage message,
        TimeSpan retryDelay,
        Action<EmailAttemptFailure> onFailedAttempt,
        CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await sender.SendAsync(message, cancellationToken);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                var smtpStatus = ex is SmtpException smtp ? smtp.StatusCode.ToString() : "n/a";
                var isFinal = attempt >= MaxAttempts;
                onFailedAttempt(new EmailAttemptFailure(attempt, ex.GetType().Name, smtpStatus, isFinal));

                if (isFinal)
                {
                    return false;
                }
            }

            if (retryDelay > TimeSpan.Zero)
            {
                await Task.Delay(retryDelay, cancellationToken);
            }
        }
    }
}

/// <summary>Échec d'une tentative, sans l'exception elle-même (son message peut contenir l'adresse).</summary>
internal readonly record struct EmailAttemptFailure(int Attempt, string ExceptionType, string SmtpStatus, bool IsFinal);
