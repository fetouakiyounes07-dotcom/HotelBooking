using HotelBooking.Application.Common;
using HotelBooking.Application.Restaurant;

namespace HotelBooking.Application.Abstractions;

/// <summary>Réservation et annulation de tables du restaurant.</summary>
public interface IRestaurantBookingService
{
    /// <summary>
    /// Réserve une table. Sans TableId, attribue la plus petite table libre assez grande (puis par nom).
    /// Vérification de disponibilité et insertion dans une même transaction Serializable.
    /// </summary>
    Task<CreateRestaurantBookingResult> BookAsync(
        CreateRestaurantBookingRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Annule une réservation du client, au plus tard RestaurantRules.CancellationNoticeHours avant le créneau.
    /// La ligne est conservée : statut Cancelled et CancelledAtUtc renseigné.
    /// </summary>
    Task<CancelRestaurantBookingResult> CancelAsync(
        int bookingId,
        int customerId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Réservation portant cette référence RB-AAAA-NNNN, ou null si elle n'existe pas ou si la référence est mal formée.
    /// Ne filtre pas par client : l'appelant vérifie que la réservation appartient bien au client connecté.
    /// </summary>
    Task<RestaurantBookingDto?> GetByReferenceAsync(
        string reference,
        CancellationToken cancellationToken = default);

    /// <summary>Réservations du client, de la plus récente à la plus ancienne, paginées côté serveur.</summary>
    Task<PagedResult<RestaurantBookingDto>> GetByCustomerAsync(
        int customerId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);
}
