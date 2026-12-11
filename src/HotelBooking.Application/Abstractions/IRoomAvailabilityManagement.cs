using HotelBooking.Application.Rooms;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Disponibilité des chambres côté back-office : activation, blocages (travaux). Réservé aux comptes Admin actifs,
/// vérifié en base à chaque opération. Une réservation et un blocage ne se chevauchent jamais, grâce au même verrou
/// que la création de réservation.
/// </summary>
public interface IRoomAvailabilityManagement
{
    /// <summary>Toutes les chambres, par numéro. Vide si non autorisé.</summary>
    Task<IReadOnlyList<RoomAdminDto>> GetRoomsAsync(int staffUserId, CancellationToken cancellationToken = default);

    /// <summary>Blocages de la chambre qui ne sont pas encore terminés, par date de début.</summary>
    Task<IReadOnlyList<RoomBlockDto>> GetBlocksAsync(int staffUserId, int roomId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Désactiver une chambre est refusé tant qu'elle a des réservations à venir. Activer une chambre déjà active réussit.
    /// </summary>
    Task<RoomAvailabilityResult> SetActiveAsync(int staffUserId, int roomId, bool isActive, CancellationToken cancellationToken = default);

    Task<RoomAvailabilityResult> AddBlockAsync(int staffUserId, int roomId, RoomBlockRequest request, CancellationToken cancellationToken = default);

    /// <summary>Supprime un blocage pas encore terminé. Un blocage terminé reste dans l'historique.</summary>
    Task<RoomAvailabilityResult> RemoveBlockAsync(int staffUserId, int blockId, CancellationToken cancellationToken = default);
}
