using HotelBooking.Application.Common;
using HotelBooking.Application.Spa;

namespace HotelBooking.Application.Abstractions;

/// <summary>Demandes de soin au spa envoyées par les clients.</summary>
public interface ISpaBookingRequestRepository
{
    /// <summary>
    /// Enregistre une demande en attente après contrôle des règles (SpaBookingRules) : date non passée
    /// par rapport à <paramref name="today"/> (date locale de l'hôtel), heure d'ouverture, précisions,
    /// prestation existante et active, fiche client existante. Les refus sont renvoyés dans le résultat.
    /// </summary>
    Task<CreateSpaBookingRequestResult> CreateAsync(
        CreateSpaBookingRequest request,
        DateOnly today,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Demandes d'un client, tous statuts confondus, de la date souhaitée la plus récente à la plus ancienne.
    /// Tri et pagination côté serveur.
    /// </summary>
    Task<PagedResult<SpaBookingRequestDto>> GetByCustomerAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Demandes en attente (Pending) de tous les clients, à traiter par le personnel : de la date et de l'heure
    /// souhaitées les plus proches aux plus lointaines. Filtrage, tri et pagination côté serveur.
    /// </summary>
    Task<PagedResult<PendingSpaRequestDto>> GetPendingAsync(
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
