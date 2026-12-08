using HotelBooking.Application.Common;
using HotelBooking.Application.Reservations;

namespace HotelBooking.Application.Abstractions;

public interface IReservationRepository
{
    /// <summary>
    /// Crée une réservation de façon atomique : contrôles, disponibilité, tarif figé et référence
    /// dans une même transaction Serializable. Les refus métier sont renvoyés dans le résultat, pas en exception.
    /// </summary>
    Task<CreateReservationResult> CreateAsync(
        CreateReservationRequest request,
        CancellationToken cancellationToken = default);

    Task<ReservationDto?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    Task<ReservationDto?> GetByReferenceAsync(string reference, CancellationToken cancellationToken = default);

    /// <summary>
    /// Réservations d'un client, tous statuts confondus, de l'arrivée la plus récente à la plus ancienne.
    /// Tri et pagination côté serveur.
    /// </summary>
    Task<PagedResult<ReservationDto>> GetByCustomerAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Prochaine réservation du client : séjour en cours ou à venir à la date <paramref name="today"/>,
    /// dans un statut qui occupe la chambre, l'arrivée la plus proche d'abord. Null s'il n'y en a pas.
    /// </summary>
    Task<ReservationDto?> GetNextForCustomerAsync(
        int customerId,
        DateOnly today,
        CancellationToken cancellationToken = default);
}
