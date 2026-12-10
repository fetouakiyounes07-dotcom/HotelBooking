using HotelBooking.Domain.Entities;

namespace HotelBooking.Domain.Rules;

/// <summary>
/// Règles des demandes de soin au spa, écrites une seule fois (reprises par les contraintes CHECK en base).
/// Le domaine ne lit jamais l'horloge : la date du jour est fournie par l'appelant (date locale de l'hôtel).
/// </summary>
public static class SpaBookingRules
{
    /// <summary>Première heure de soin pouvant être demandée (incluse).</summary>
    public static readonly TimeOnly OpeningTime = new(9, 0);

    /// <summary>Dernière heure de soin pouvant être demandée (incluse) : un soin de 90 min finit à 21h00.</summary>
    public static readonly TimeOnly ClosingTime = new(19, 30);

    /// <summary>Longueur maximale des précisions du client, alignée sur la colonne.</summary>
    public const int MaxNotesLength = 500;

    /// <summary>Date souhaitée qui n'est pas dans le passé : le jour même est accepté.</summary>
    public static bool IsNotInPast(DateOnly requestedDate, DateOnly today)
        => requestedDate >= today;

    /// <summary>Heure souhaitée entre OpeningTime et ClosingTime, bornes incluses.</summary>
    public static bool IsWithinOpeningHours(TimeOnly requestedTime)
        => requestedTime >= OpeningTime && requestedTime <= ClosingTime;

    /// <summary>Précisions facultatives : absentes, ou au plus MaxNotesLength caractères.</summary>
    public static bool IsValidNotes(string? notes)
        => notes is null || notes.Length <= MaxNotesLength;

    /// <summary>Seule une prestation active peut être demandée.</summary>
    public static bool CanBeRequested(SpaService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        return service.IsActive;
    }

    /// <summary>Précisions nettoyées : espaces de début et de fin retirés, null si vides.</summary>
    public static string? NormalizeNotes(string? notes)
        => TextRules.NormalizeOptional(notes);
}
