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

    /// <summary>
    /// Séjour en cours ou à venir à la date <paramref name="today"/> : la nuit du départ n'est pas comptée
    /// ([CheckIn, CheckOut) demi-ouvert), donc un séjour dont le départ est aujourd'hui est terminé.
    /// Dates seules, sans filtre de statut. Traduisible par EF Core.
    /// </summary>
    public static Expression<Func<Reservation, bool>> IsCurrentOrUpcoming(DateOnly today)
        => r => r.CheckOut > today;

    /// <summary>Nombre de nuits de [checkIn, checkOut).</summary>
    public static int CountNights(DateOnly checkIn, DateOnly checkOut)
        => checkOut.DayNumber - checkIn.DayNumber;

    /// <summary>Séjour valide : au moins une nuit.</summary>
    public static bool IsValidStay(DateOnly checkIn, DateOnly checkOut)
        => checkOut > checkIn;

    /// <summary>
    /// Arrivée qui n'est pas dans le passé : le jour même est accepté. <paramref name="today"/> est fourni par
    /// l'appelant (date locale de l'hôtel), le domaine ne lit jamais l'horloge.
    /// </summary>
    public static bool IsNotInPast(DateOnly checkIn, DateOnly today)
        => checkIn >= today;

    /// <summary>Montant figé à la création : tarif de nuit × nombre de nuits de [checkIn, checkOut).</summary>
    public static decimal ComputeTotal(decimal nightlyPrice, DateOnly checkIn, DateOnly checkOut)
        => nightlyPrice * CountNights(checkIn, checkOut);

    /// <summary>Occupants valides : au moins un adulte, aucun nombre négatif, total dans la capacité de la chambre.</summary>
    public static bool FitsCapacity(int adults, int children, int capacity)
        => adults >= 1 && children >= 0 && adults + children <= capacity;
}
