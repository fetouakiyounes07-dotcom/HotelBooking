using HotelBooking.Application.Email;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// File des e-mails à envoyer en arrière-plan (confirmation de réservation, décision sur une demande de soin).
/// Le contenu est relu depuis la base au moment de l'envoi.
/// </summary>
public interface IEmailQueue
{
    /// <summary>
    /// Ajoute l'e-mail à la file sans jamais attendre. Renvoie false si la file est pleine
    /// (l'e-mail n'est alors pas envoyé ; l'opération métier, elle, est bien enregistrée).
    /// </summary>
    bool TryEnqueue(EmailJob job);
}
