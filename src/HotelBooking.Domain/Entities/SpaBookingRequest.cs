using HotelBooking.Domain.Common;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Entities;

/// <summary>
/// Demande de soin envoyée par un client pour une prestation du spa, à une date et une heure souhaitées.
/// Ce n'est pas un rendez-vous : le spa la confirme ou la décline. Règles dans SpaBookingRules.
/// </summary>
public class SpaBookingRequest : BaseEntity
{
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public int SpaServiceId { get; set; }
    public SpaService SpaService { get; set; } = null!;

    public DateOnly RequestedDate { get; set; }
    public TimeOnly RequestedTime { get; set; }

    /// <summary>Précisions du client, facultatives (SpaBookingRules.MaxNotesLength caractères au plus).</summary>
    public string? Notes { get; set; }

    public SpaRequestStatus Status { get; set; } = SpaRequestStatus.Pending;

    public DateTime CreatedAtUtc { get; set; }
}
