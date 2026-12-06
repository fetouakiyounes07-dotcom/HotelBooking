using System.Linq.Expressions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Rules;

/// <summary>
/// Règles de séjour, écrites une seule fois. Tous les intervalles sont demi-ouverts [début, fin).
/// </summary>
public static class ReservationRules
{
    /// <summary>Statuts qui occupent une chambre. Filtre appliqué par les services, séparément de OverlapsStay.</summary>
    public static readonly IReadOnlyCollection<ReservationStatus> OccupyingStatuses = new[]
    {
        ReservationStatus.Pending,
        ReservationStatus.Confirmed,
        ReservationStatus.CheckedIn
    };

    /// <summary>Réservation dont les dates chevauchent [start, end). Dates seules, sans filtre de statut. Traduisible par EF Core.</summary>
    public static Expression<Func<Reservation, bool>> OverlapsStay(DateOnly start, DateOnly end)
        => r => r.CheckIn < end && start < r.CheckOut;

    /// <summary>Blocage dont les dates chevauchent [start, end). Traduisible par EF Core.</summary>
    public static Expression<Func<RoomBlock, bool>> BlockOverlapsStay(DateOnly start, DateOnly end)
        => b => b.StartDate < end && start < b.EndDate;

    /// <summary>Nombre de nuits de [checkIn, checkOut).</summary>
    public static int CountNights(DateOnly checkIn, DateOnly checkOut)
        => checkOut.DayNumber - checkIn.DayNumber;

    /// <summary>Séjour valide : au moins une nuit.</summary>
    public static bool IsValidStay(DateOnly checkIn, DateOnly checkOut)
        => checkOut > checkIn;
}
