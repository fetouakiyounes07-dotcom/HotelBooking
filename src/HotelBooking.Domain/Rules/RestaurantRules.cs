using System.Linq.Expressions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Rules;

/// <summary>
/// Règles du restaurant, écrites une seule fois (reprises par les contraintes CHECK en base).
/// Un créneau est demi-ouvert [début, début + SlotDurationMinutes) et se termine au plus tard à ServiceEnd.
/// Le domaine ne lit jamais l'horloge : la date et l'heure locales de l'hôtel sont fournies par l'appelant.
/// Les règles renvoient un booléen ; une exception signale seulement une erreur de l'appelant
/// (argument nul, créneau invalide passé à une méthode qui exige un créneau valide).
/// </summary>
public static class RestaurantRules
{
    /// <summary>Début du service : premier début de créneau possible (inclus).</summary>
    public static readonly TimeOnly ServiceStart = new(12, 0);

    /// <summary>Fin du service : aucun créneau ne se termine après cette heure.</summary>
    public static readonly TimeOnly ServiceEnd = new(22, 30);

    /// <summary>Pas entre deux débuts de créneau, en minutes.</summary>
    public const int SlotStepMinutes = 30;

    /// <summary>Durée d'un créneau, en minutes.</summary>
    public const int SlotDurationMinutes = 90;

    /// <summary>Dernier début de créneau possible (inclus) : ServiceEnd − SlotDurationMinutes, soit 21 h 00.</summary>
    public static readonly TimeOnly LastSlotStart = ServiceEnd.AddMinutes(-SlotDurationMinutes);

    public const int MinTableCapacity = 1;
    public const int MaxTableCapacity = 12;

    /// <summary>Longueur maximale d'un nom de table, alignée sur la colonne.</summary>
    public const int MaxTableNameLength = 40;

    /// <summary>Longueur maximale des précisions du client, alignée sur la colonne.</summary>
    public const int MaxNotesLength = 500;

    /// <summary>Statuts qui occupent une table. Filtre appliqué par les services, séparément de OverlapsSlot.</summary>
    public static readonly IReadOnlyCollection<RestaurantBookingStatus> OccupyingStatuses = new[]
    {
        RestaurantBookingStatus.Confirmed
    };

    private static readonly long SlotStepTicks = TimeSpan.FromMinutes(SlotStepMinutes).Ticks;

    /// <summary>Tous les débuts de créneau possibles, de ServiceStart à LastSlotStart, dans l'ordre.</summary>
    public static readonly IReadOnlyList<TimeOnly> SlotStarts = BuildSlotStarts();

    /// <summary>Nom de table valide : non nul, de 1 à MaxTableNameLength caractères une fois les espaces retirés.</summary>
    public static bool IsValidTableName(string? name)
        => name is not null && name.Trim().Length is >= 1 and <= MaxTableNameLength;

    /// <summary>Nom de table nettoyé : espaces de début et de fin retirés.</summary>
    public static string NormalizeTableName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Trim();
    }

    /// <summary>Capacité acceptée : entre MinTableCapacity et MaxTableCapacity, bornes incluses.</summary>
    public static bool IsValidTableCapacity(int capacity)
        => capacity is >= MinTableCapacity and <= MaxTableCapacity;

    /// <summary>
    /// Début de créneau valide : entre ServiceStart et LastSlotStart (inclus), sur un multiple de SlotStepMinutes,
    /// sans secondes ni fractions de seconde.
    /// </summary>
    public static bool IsValidSlot(TimeOnly start)
        => start >= ServiceStart && start <= LastSlotStart && start.Ticks % SlotStepTicks == 0;

    /// <summary>Fin (exclue) du créneau qui commence à <paramref name="start"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Si <paramref name="start"/> n'est pas un créneau valide.</exception>
    public static TimeOnly SlotEnd(TimeOnly start)
    {
        EnsureValidSlot(start, nameof(start));
        return start.AddMinutes(SlotDurationMinutes);
    }

    /// <summary>Nombre de personnes accepté : au moins une, et pas plus que la capacité de la table.</summary>
    public static bool FitsTable(int partySize, int capacity)
        => partySize >= 1 && partySize <= capacity;

    /// <summary>
    /// Créneau qui n'est pas dans le passé : date future, ou date du jour avec un début strictement
    /// postérieur à <paramref name="now"/>. <paramref name="today"/> et <paramref name="now"/> sont la date
    /// et l'heure locales de l'hôtel, fournies par l'appelant.
    /// </summary>
    public static bool IsNotInPast(DateOnly date, TimeOnly start, DateOnly today, TimeOnly now)
        => date > today || (date == today && start > now);

    /// <summary>
    /// Deux créneaux de la même table se chevauchent : même date et intervalles demi-ouverts qui se recoupent.
    /// Deux créneaux contigus (19 h 00 puis 20 h 30) ne se chevauchent pas.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si l'un des débuts n'est pas un créneau valide.</exception>
    public static bool SlotsOverlap(DateOnly dateA, TimeOnly startA, DateOnly dateB, TimeOnly startB)
    {
        EnsureValidSlot(startA, nameof(startA));
        EnsureValidSlot(startB, nameof(startB));
        return dateA == dateB && startA < SlotEnd(startB) && startB < SlotEnd(startA);
    }

    /// <summary>
    /// Réservation dont le créneau chevauche celui qui commence à <paramref name="start"/> le <paramref name="date"/>.
    /// Date et heure seules, sans filtre de table ni de statut. Bornes calculées ici : traduisible par EF Core.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si <paramref name="start"/> n'est pas un créneau valide.</exception>
    public static Expression<Func<RestaurantBooking, bool>> OverlapsSlot(DateOnly date, TimeOnly start)
    {
        EnsureValidSlot(start, nameof(start));

        // [b, b + d) et [s, s + d) se recoupent si et seulement si s − d < b < s + d.
        var lowerExclusive = start.AddMinutes(-SlotDurationMinutes);
        var upperExclusive = start.AddMinutes(SlotDurationMinutes);
        return b => b.Date == date && b.StartTime > lowerExclusive && b.StartTime < upperExclusive;
    }

    /// <summary>Précisions facultatives : absentes, ou au plus MaxNotesLength caractères.</summary>
    public static bool IsValidNotes(string? notes)
        => notes is null || notes.Length <= MaxNotesLength;

    /// <summary>Précisions nettoyées : espaces de début et de fin retirés, null si vides.</summary>
    public static string? NormalizeNotes(string? notes)
        => TextRules.NormalizeOptional(notes);

    /// <summary>Seule une table active peut être réservée.</summary>
    public static bool CanBeBooked(RestaurantTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return table.IsActive;
    }

    /// <summary>
    /// Table qui peut recevoir le groupe : version traduisible par EF Core de CanBeBooked(table) et
    /// FitsTable(partySize, table.Capacity), pour filtrer les tables en base.
    /// </summary>
    public static Expression<Func<RestaurantTable, bool>> IsBookableFor(int partySize)
        => t => t.IsActive && partySize >= 1 && partySize <= t.Capacity;

    /// <summary>Seule une réservation confirmée peut être annulée.</summary>
    public static bool CanCancel(RestaurantBookingStatus status)
        => status == RestaurantBookingStatus.Confirmed;

    /// <summary>Préavis d'annulation : le client annule au plus tard ce nombre d'heures avant le début du créneau.</summary>
    public const int CancellationNoticeHours = 2;

    /// <summary>
    /// Dernier moment (heure locale de l'hôtel, inclus) où le client peut annuler le créneau qui commence
    /// à <paramref name="start"/> le <paramref name="date"/> : début du créneau moins CancellationNoticeHours.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si <paramref name="start"/> n'est pas un créneau valide.</exception>
    public static DateTime CancellationDeadline(DateOnly date, TimeOnly start)
    {
        EnsureValidSlot(start, nameof(start));
        return date.ToDateTime(start).AddHours(-CancellationNoticeHours);
    }

    /// <summary>
    /// Annulation acceptée : réservation confirmée et heure locale de l'hôtel (<paramref name="today"/>,
    /// <paramref name="now"/>, fournies par l'appelant) au plus tard à CancellationDeadline, borne incluse.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Si <paramref name="start"/> n'est pas un créneau valide.</exception>
    public static bool CanCancelAt(
        RestaurantBookingStatus status, DateOnly date, TimeOnly start, DateOnly today, TimeOnly now)
        => CanCancel(status) && today.ToDateTime(now) <= CancellationDeadline(date, start);

    private static void EnsureValidSlot(TimeOnly start, string paramName)
    {
        if (!IsValidSlot(start))
        {
            throw new ArgumentOutOfRangeException(paramName, start,
                $"Le début de créneau doit être compris entre {ServiceStart:HH\\:mm} et {LastSlotStart:HH\\:mm}, par pas de {SlotStepMinutes} minutes.");
        }
    }

    private static TimeOnly[] BuildSlotStarts()
    {
        var slots = new List<TimeOnly>();
        for (var t = ServiceStart; t <= LastSlotStart; t = t.AddMinutes(SlotStepMinutes))
        {
            slots.Add(t);
        }

        return slots.ToArray();
    }
}
