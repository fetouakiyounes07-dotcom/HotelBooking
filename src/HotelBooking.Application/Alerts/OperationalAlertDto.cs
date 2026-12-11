using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Alerts;

/// <summary>
/// Alerte calculée à la demande (non enregistrée) : arrivée ou départ du jour, solde à régler pour un séjour proche.
/// Balance n'est renseigné que pour les alertes de paiement.
/// </summary>
public sealed record OperationalAlertDto(
    AlertType Type,
    AlertSeverity Severity,
    string Message,
    int ReservationId,
    string Reference,
    decimal? Balance);
