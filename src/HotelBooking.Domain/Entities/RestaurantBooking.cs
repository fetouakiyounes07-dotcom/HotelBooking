using HotelBooking.Domain.Common;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Entities;

/// <summary>
/// Réservation d'une table au restaurant, sur un créneau demi-ouvert [StartTime, StartTime + 90 min).
/// Règles dans RestaurantRules.
/// </summary>
public class RestaurantBooking : BaseEntity
{
    /// <summary>Référence lisible et unique, au format RB-AAAA-NNNN (voir RestaurantBookingReference).</summary>
    public string Reference { get; set; } = string.Empty;

    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public int RestaurantTableId { get; set; }
    public RestaurantTable RestaurantTable { get; set; } = null!;

    public DateOnly Date { get; set; }

    /// <summary>Début du créneau (RestaurantRules.IsValidSlot) ; fin = RestaurantRules.SlotEnd(StartTime).</summary>
    public TimeOnly StartTime { get; set; }

    public int PartySize { get; set; }

    /// <summary>Précisions du client, facultatives (RestaurantRules.MaxNotesLength caractères au plus). Jamais journalisées.</summary>
    public string? Notes { get; set; }

    public RestaurantBookingStatus Status { get; set; } = RestaurantBookingStatus.Confirmed;

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>Date de l'annulation (UTC) ; null tant que la réservation n'est pas annulée.</summary>
    public DateTime? CancelledAtUtc { get; set; }
}
