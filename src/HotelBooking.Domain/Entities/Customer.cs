using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

public class Customer : BaseEntity
{
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string? Address { get; set; }
    public string? Country { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public int? UserId { get; set; }
    public User? User { get; set; }

    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
}
