namespace HotelBooking.Application.Spa;

/// <summary>
/// Demande de soin en attente, vue par le personnel (back-office) : client, prestation et durée courantes.
/// Données personnelles (nom du client, précisions) destinées à l'affichage uniquement, jamais aux journaux.
/// </summary>
public sealed record PendingSpaRequestDto(
    int Id,
    DateOnly RequestedDate,
    TimeOnly RequestedTime,
    int CustomerId,
    string CustomerName,
    string ServiceName,
    int DurationMinutes,
    string? Notes);
