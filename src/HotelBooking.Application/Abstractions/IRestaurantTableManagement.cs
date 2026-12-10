using HotelBooking.Application.Restaurant;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Gestion des tables du restaurant, réservée aux comptes Admin actifs. Chaque opération reçoit l'identifiant
/// du compte qui agit, vérifié en base ; un autre compte reçoit RestaurantTableError.NotAuthorized.
/// </summary>
public interface IRestaurantTableManagement
{
    /// <summary>Toutes les tables, actives ou non, avec le nombre de réservations confirmées à venir. Vide si non autorisé.</summary>
    Task<IReadOnlyList<RestaurantTableDto>> GetTablesAsync(int staffUserId, CancellationToken cancellationToken = default);

    /// <summary>Réservations confirmées à venir (aujourd'hui ou plus tard) pour une table. Vide si non autorisé.</summary>
    Task<IReadOnlyList<RestaurantTableBookingDto>> GetUpcomingBookingsAsync(int staffUserId, int tableId, CancellationToken cancellationToken = default);

    Task<RestaurantTableResult> CreateAsync(int staffUserId, RestaurantTableRequest request, CancellationToken cancellationToken = default);

    Task<RestaurantTableResult> UpdateAsync(int staffUserId, int tableId, RestaurantTableRequest request, CancellationToken cancellationToken = default);

    /// <summary>Désactive ou réactive une table. Une désactivation est refusée tant qu'il reste des réservations à venir.</summary>
    Task<RestaurantTableResult> SetActiveAsync(int staffUserId, int tableId, bool isActive, CancellationToken cancellationToken = default);

    /// <summary>Supprime une table qui n'a jamais reçu de réservation ; sinon, il faut la désactiver.</summary>
    Task<RestaurantTableResult> DeleteAsync(int staffUserId, int tableId, CancellationToken cancellationToken = default);
}
