using HotelBooking.Application.Rooms;

namespace HotelBooking.Application.Abstractions;

/// <summary>Lecture du catalogue des chambres et de leurs types (sans notion de disponibilité).</summary>
public interface IRoomCatalog
{
    /// <summary>Tous les types de chambre, triés par tarif puis par nom.</summary>
    Task<IReadOnlyList<RoomTypeDto>> GetRoomTypesAsync(CancellationToken cancellationToken = default);

    /// <summary>Résumé de la chambre, ou null si elle n'existe pas. Les chambres inactives sont renvoyées.</summary>
    Task<RoomSummaryDto?> GetRoomSummaryAsync(int roomId, CancellationToken cancellationToken = default);
}
