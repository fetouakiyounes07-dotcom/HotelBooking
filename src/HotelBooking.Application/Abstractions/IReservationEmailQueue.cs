namespace HotelBooking.Application.Abstractions;

/// <summary>
/// File des e-mails de confirmation à envoyer. Seul l'identifiant de la réservation y est placé :
/// le contenu est relu depuis la base au moment de l'envoi, en arrière-plan.
/// </summary>
public interface IReservationEmailQueue
{
    /// <summary>
    /// Ajoute la réservation à la file sans jamais attendre. Renvoie false si la file est pleine
    /// (l'e-mail n'est alors pas envoyé ; la réservation, elle, est bien enregistrée).
    /// </summary>
    bool TryEnqueue(int reservationId);
}
