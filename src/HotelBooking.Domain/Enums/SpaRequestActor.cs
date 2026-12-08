namespace HotelBooking.Domain.Enums;

/// <summary>Auteur d'un changement de statut d'une demande de soin.</summary>
public enum SpaRequestActor
{
    /// <summary>Membre du personnel (administrateur ou employé).</summary>
    Staff,
    /// <summary>Client à l'origine de la demande.</summary>
    Customer
}
