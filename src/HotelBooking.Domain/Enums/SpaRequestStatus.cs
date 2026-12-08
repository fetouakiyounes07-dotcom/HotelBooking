namespace HotelBooking.Domain.Enums;

/// <summary>Statut d'une demande de soin au spa. Stocké en texte.</summary>
public enum SpaRequestStatus
{
    /// <summary>Envoyée par le client, en attente de confirmation par le spa.</summary>
    Pending,
    Confirmed,
    Declined,
    Cancelled
}
