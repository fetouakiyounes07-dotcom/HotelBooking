using HotelBooking.Application.Restaurant;

namespace HotelBooking.Application.Abstractions;

/// <summary>Gestion des tables du restaurant par le personnel (back-office).</summary>
public interface IRestaurantTableManagement
{
    /// <summary>Toutes les tables, actives ou non, avec le nombre de réservations confirmées à venir.</summary>
    Task<IReadOnlyList<RestaurantTableDto>> GetTablesAsync(CancellationToken cancellationToken = default);

    /// <summary>Réservations confirmées à venir (aujourd'hui ou plus tard) pour une table.</summary>
    Task<IReadOnlyList<RestaurantTableBookingDto>> GetUpcomingBookingsAsync(int tableId, CancellationToken cancellationToken = default);

    Task<RestaurantTableResult> CreateAsync(RestaurantTableRequest request, CancellationToken cancellationToken = default);

    Task<RestaurantTableResult> UpdateAsync(int tableId, RestaurantTableRequest request, CancellationToken cancellationToken = default);

    /// <summary>Désactive ou réactive une table. Une désactivation est refusée tant qu'il reste des réservations à venir.</summary>
    Task<RestaurantTableResult> SetActiveAsync(int tableId, bool isActive, CancellationToken cancellationToken = default);

    /// <summary>Supprime une table qui n'a jamais reçu de réservation ; sinon, il faut la désactiver.</summary>
    Task<RestaurantTableResult> DeleteAsync(int tableId, CancellationToken cancellationToken = default);
}
