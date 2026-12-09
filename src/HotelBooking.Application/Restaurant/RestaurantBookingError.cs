namespace HotelBooking.Application.Restaurant;

/// <summary>Motifs de refus d'une recherche de tables ou d'une réservation.</summary>
public enum RestaurantBookingError
{
    /// <summary>Début hors service ou hors grille (RestaurantRules.IsValidSlot).</summary>
    InvalidSlot,
    /// <summary>Créneau déjà commencé ou passé, à l'heure locale de l'hôtel.</summary>
    SlotInPast,
    /// <summary>Moins d'une personne.</summary>
    InvalidPartySize,
    /// <summary>Précisions trop longues (RestaurantRules.MaxNotesLength).</summary>
    InvalidNotes,
    CustomerNotFound,
    /// <summary>Table choisie (back-office) introuvable.</summary>
    TableNotFound,
    /// <summary>Table choisie (back-office) désactivée.</summary>
    TableInactive,
    /// <summary>Table choisie (back-office) trop petite pour le groupe.</summary>
    CapacityExceeded,
    /// <summary>
    /// Aucune table active ne peut accueillir le groupe. Réunir des tables n'est pas prévu :
    /// le message affiché invite à contacter l'hôtel.
    /// </summary>
    NoTableLargeEnough,
    /// <summary>Toutes les tables assez grandes sont prises sur ce créneau.</summary>
    NoTableAvailable,
    /// <summary>Table choisie (back-office) déjà réservée sur un créneau qui chevauche.</summary>
    TableUnavailable
}
