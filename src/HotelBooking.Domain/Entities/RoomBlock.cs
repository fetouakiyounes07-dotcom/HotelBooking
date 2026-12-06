using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

public class RoomBlock : BaseEntity
{
    public int RoomId { get; set; }
    public Room Room { get; set; } = null!;

    /// <summary>Blocage demi-ouvert [StartDate, EndDate).</summary>
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    public string Reason { get; set; } = string.Empty;
}
