using HotelBooking.Domain.Common;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Entities;

public class Reservation : BaseEntity
{
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    public int RoomId { get; set; }
    public Room Room { get; set; } = null!;

    /// <summary>Séjour demi-ouvert [CheckIn, CheckOut).</summary>
    public DateOnly CheckIn { get; set; }
    public DateOnly CheckOut { get; set; }

    public int Adults { get; set; }
    public int Children { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;

    /// <summary>Tarif figé à la création ; jamais recalculé à l'affichage.</summary>
    public decimal NightlyPrice { get; set; }

    /// <summary>Montant figé à la création ; jamais recalculé à l'affichage.</summary>
    public decimal TotalAmount { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CancelledAt { get; set; }

    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<Alert> Alerts { get; set; } = new List<Alert>();
}
