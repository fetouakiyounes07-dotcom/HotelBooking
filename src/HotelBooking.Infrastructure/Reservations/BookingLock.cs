using System.Data;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Reservations;

/// <summary>
/// Verrou applicatif unique des écritures qui touchent la disponibilité ou le solde d'une réservation
/// (création de réservation, blocages, désactivations, paiements). À prendre dans une transaction Serializable
/// ouverte sur le même DbContext, pour que ces écritures soient strictement sérialisées.
/// </summary>
internal static class BookingLock
{
    public const int TimeoutMilliseconds = 5000;

    public static async Task AcquireAsync(HotelDbContext db, CancellationToken cancellationToken)
    {
        var result = new SqlParameter("@result", SqlDbType.Int) { Direction = ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync(
            "EXEC @result = sp_getapplock @Resource = @resource, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = @timeout;",
            new object[]
            {
                result,
                new SqlParameter("@resource", SqlDbType.NVarChar, 255) { Value = ReservationRepository.CreationLockResource },
                new SqlParameter("@timeout", SqlDbType.Int) { Value = TimeoutMilliseconds }
            },
            cancellationToken);

        // 0 ou 1 : verrou obtenu ; négatif : refusé ou délai dépassé.
        var code = (int)result.Value!;
        if (code < 0)
        {
            throw new InvalidOperationException(
                $"sp_getapplock a renvoyé le code {code} pour le verrou {ReservationRepository.CreationLockResource}.");
        }
    }
}
