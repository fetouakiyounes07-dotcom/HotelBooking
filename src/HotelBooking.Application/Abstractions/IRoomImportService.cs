using HotelBooking.Application.Imports;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Import de chambres depuis un fichier CSV ou Excel. Tout ou rien : une seule ligne invalide, et aucune chambre
/// n'est créée. Réservé aux comptes Admin actifs, vérifié en base ; un autre compte reçoit NotAuthorized.
/// </summary>
public interface IRoomImportService
{
    Task<RoomImportOutcome> ImportAsync(
        int staffUserId, ImportFileFormat format, byte[] content, CancellationToken cancellationToken = default);
}
