namespace HotelBooking.Application.Rooms;

/// <summary>Chambre vue par le personnel, avec ce qui reste à venir : réservations occupantes et blocages.</summary>
public sealed record RoomAdminDto(
    int Id,
    string Number,
    int Floor,
    string RoomTypeName,
    bool IsActive,
    int UpcomingReservationCount,
    int UpcomingBlockCount);

/// <summary>Blocage d'une chambre, sur [StartDate, EndDate).</summary>
public sealed record RoomBlockDto(int Id, int RoomId, DateOnly StartDate, DateOnly EndDate, string Reason);

public sealed record RoomBlockRequest(DateOnly StartDate, DateOnly EndDate, string Reason);

public enum RoomAvailabilityError
{
    NotAuthorized,
    NotFound,
    InvalidPeriod,
    InvalidReason,
    ReservationsOverlap,
    BlockOverlaps,
    HasUpcomingReservations,
    BlockAlreadyEnded
}

public sealed record RoomAvailabilityResult(bool Succeeded, RoomAvailabilityError? Error, RoomBlockDto? Block)
{
    public static RoomAvailabilityResult Success(RoomBlockDto? block = null) => new(true, null, block);

    public static RoomAvailabilityResult Failure(RoomAvailabilityError error) => new(false, error, null);
}
