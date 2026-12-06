using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

public class Room : BaseEntity
{
    public string Number { get; set; } = string.Empty;
    public int Floor { get; set; }
    public int RoomTypeId { get; set; }
    public RoomType RoomType { get; set; } = null!;
    public bool IsActive { get; set; } = true;

    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<RoomBlock> Blocks { get; set; } = new List<RoomBlock>();
}
