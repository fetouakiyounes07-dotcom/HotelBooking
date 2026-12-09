using HotelBooking.Application.Abstractions;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Reservations;

/// <summary>
/// Référence suivante = MAX(Reference) de l'année + 1, lu dans la transaction Serializable de la création :
/// le verrou de plage posé sur le préfixe de l'année empêche une autre transaction d'insérer la même référence.
/// L'index unique sur Reference reste le filet de sécurité.
/// Même logique pour les chambres (HB, table Reservations) et le restaurant (RB, table RestaurantBookings) :
/// chaque code a son propre compteur, qui repart de 0001 chaque année.
/// </summary>
public sealed class SqlReferenceGenerator : IReferenceGenerator, IRestaurantReferenceGenerator
{
    private readonly HotelDbContext _db;

    public SqlReferenceGenerator(HotelDbContext db)
    {
        _db = db;
    }

    /// <summary>Prochaine référence HB-AAAA-NNNN.</summary>
    public Task<string> NextAsync(int year, CancellationToken cancellationToken = default)
        => NextAsync(
            _db.Reservations.Select(r => r.Reference),
            year,
            ReservationReference.Prefix,
            ReservationReference.Format,
            ReservationReference.TryParse,
            ReservationReference.MinSequence,
            ReservationReference.MaxSequence,
            cancellationToken);

    /// <summary>Prochaine référence RB-AAAA-NNNN.</summary>
    Task<string> IRestaurantReferenceGenerator.NextAsync(int year, CancellationToken cancellationToken)
        => NextAsync(
            _db.RestaurantBookings.Select(b => b.Reference),
            year,
            RestaurantBookingReference.Prefix,
            RestaurantBookingReference.Format,
            RestaurantBookingReference.TryParse,
            RestaurantBookingReference.MinSequence,
            RestaurantBookingReference.MaxSequence,
            cancellationToken);

    private delegate bool TryParseReference(string? reference, out int year, out int sequence);

    private async Task<string> NextAsync(
        IQueryable<string> references,
        int year,
        Func<int, string> prefixOf,
        Func<int, int, string> format,
        TryParseReference tryParse,
        int minSequence,
        int maxSequence,
        CancellationToken cancellationToken)
    {
        if (_db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "La référence doit être générée dans la transaction qui insère la réservation.");
        }

        var prefix = prefixOf(year);

        var last = await references
            .Where(reference => reference.StartsWith(prefix))
            .MaxAsync(reference => (string?)reference, cancellationToken);

        if (last is null)
        {
            return format(year, minSequence);
        }

        if (!tryParse(last, out _, out var sequence))
        {
            throw new InvalidOperationException($"Référence existante mal formée pour l'année {year}.");
        }

        if (sequence >= maxSequence)
        {
            throw new InvalidOperationException($"Plus aucun numéro de réservation disponible pour l'année {year}.");
        }

        return format(year, sequence + 1);
    }
}
