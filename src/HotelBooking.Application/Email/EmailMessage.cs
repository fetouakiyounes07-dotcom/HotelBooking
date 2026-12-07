namespace HotelBooking.Application.Email;

/// <summary>E-mail en texte brut. L'expéditeur est fixé par la configuration de l'envoi, pas par l'appelant.</summary>
public sealed record EmailMessage(string To, string Subject, string Body);
