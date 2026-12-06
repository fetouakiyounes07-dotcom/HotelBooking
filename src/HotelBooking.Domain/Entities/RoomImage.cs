using HotelBooking.Domain.Common;

namespace HotelBooking.Domain.Entities;

public class RoomImage : BaseEntity
{
    public int RoomTypeId { get; set; }
    public RoomType RoomType { get; set; } = null!;
    public string FileName { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}
