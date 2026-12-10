using HotelBooking.Application.Email;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Enregistre un e-mail à envoyer dans la transaction en cours. N'enregistre rien en base : c'est le SaveChanges
/// de l'appelant, avant son commit, qui rend l'e-mail durable avec la réservation.
/// </summary>
public interface IOutboxWriter
{
    void Add(EmailJob job);
}
