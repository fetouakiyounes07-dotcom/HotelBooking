using HotelBooking.Application.Abstractions;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Reservations;

/// <summary>
/// Référence suivante = MAX(Reference) de l'année + 1, lu dans la transaction Serializable de la création :
/// le verrou de plage posé sur le préfixe de l'année empêche une autre transaction d'insérer la même référence.
/// L'index unique sur Reference reste le filet de sécurité.
/// </summary>
public sealed class SqlReferenceGenerator : IReferenceGenerator
{
    private readonly HotelDbContext _db;

    public SqlReferenceGenerator(HotelDbContext db)
    {
        _db = db;
    }

    public async Task<string> NextAsync(int year, CancellationToken cancellationToken = default)
    {
        if (_db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "La référence doit être générée dans la transaction qui insère la réservation.");
        }

        var prefix = ReservationReference.Prefix(year);

        var last = await _db.Reservations
            .Where(r => r.Reference.StartsWith(prefix))
            .MaxAsync(r => (string?)r.Reference, cancellationToken);

        if (last is null)
        {
            return ReservationReference.Format(year, ReservationReference.MinSequence);
        }

        if (!ReservationReference.TryParse(last, out _, out var sequence))
        {
            throw new InvalidOperationException($"Référence existante mal formée pour l'année {year}.");
        }

        if (sequence >= ReservationReference.MaxSequence)
        {
            throw new InvalidOperationException($"Plus aucun numéro de réservation disponible pour l'année {year}.");
        }

        return ReservationReference.Format(year, sequence + 1);
    }
}
