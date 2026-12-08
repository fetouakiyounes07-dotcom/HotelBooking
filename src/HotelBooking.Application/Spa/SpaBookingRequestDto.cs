using HotelBooking.Domain.Enums;

namespace HotelBooking.Application.Spa;

/// <summary>Demande de soin en lecture, avec l'intitulé et la durée courants de la prestation.</summary>
public sealed record SpaBookingRequestDto(
    int Id,
    int SpaServiceId,
    string ServiceName,
    string CategoryName,
    int DurationMinutes,
    DateOnly RequestedDate,
    TimeOnly RequestedTime,
    string? Notes,
    SpaRequestStatus Status,
    DateTime CreatedAtUtc);
