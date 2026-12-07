using HotelBooking.Application.Email;

namespace HotelBooking.Application.Abstractions;

public interface IEmailSender
{
    /// <summary>Envoie le message ; lève une exception en cas d'échec (les relances sont à la charge de l'appelant).</summary>
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default);
}
