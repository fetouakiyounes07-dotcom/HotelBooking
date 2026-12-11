using HotelBooking.Application.Payments;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Paiements des réservations, réservés aux comptes Admin actifs (vérifié en base à chaque opération).
/// Un paiement ne dépasse jamais le solde restant ; une réservation annulée n'accepte plus de paiement.
/// </summary>
public interface IPaymentManagement
{
    /// <summary>Réservations occupantes dont le départ n'est pas passé, par date d'arrivée. Vide si non autorisé.</summary>
    Task<IReadOnlyList<OpenReservationDto>> GetOpenReservationsAsync(int staffUserId, CancellationToken cancellationToken = default);

    /// <summary>Paiements et solde d'une réservation. Null si non autorisé ou introuvable.</summary>
    Task<ReservationPaymentsDto?> GetReservationPaymentsAsync(int staffUserId, int reservationId, CancellationToken cancellationToken = default);

    Task<PaymentResult> RecordPaymentAsync(int staffUserId, int reservationId, RecordPaymentRequest request, CancellationToken cancellationToken = default);
}
