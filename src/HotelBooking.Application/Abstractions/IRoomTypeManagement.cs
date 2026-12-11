using HotelBooking.Application.Rooms;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Gestion des types de chambre et de leurs tarifs, réservée aux comptes Admin actifs. Chaque opération
/// reçoit l'identifiant du compte qui agit, vérifié en base ; un autre compte reçoit RoomTypeError.NotAuthorized.
/// Un type n'est pas supprimé ici : des chambres peuvent y être rattachées.
/// </summary>
public interface IRoomTypeManagement
{
    /// <summary>Tous les types, du moins cher au plus cher. Vide si non autorisé.</summary>
    Task<IReadOnlyList<RoomTypeAdminDto>> GetRoomTypesAsync(int staffUserId, CancellationToken cancellationToken = default);

    Task<RoomTypeResult> CreateAsync(int staffUserId, RoomTypeRequest request, CancellationToken cancellationToken = default);

    Task<RoomTypeResult> UpdateAsync(int staffUserId, int roomTypeId, RoomTypeRequest request, CancellationToken cancellationToken = default);
}
