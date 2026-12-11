namespace HotelBooking.Application.Rooms;

/// <summary>
/// Type de chambre vu par le personnel. Le tarif modifié ne touche pas les réservations existantes :
/// leur tarif est figé à la création.
/// </summary>
public sealed record RoomTypeAdminDto(
    int Id,
    string Name,
    int Capacity,
    decimal PricePerNight,
    string? Description,
    int RoomCount,
    int ImageCount);

/// <summary>Données saisies pour créer ou modifier un type de chambre.</summary>
public sealed record RoomTypeRequest(string Name, int Capacity, decimal PricePerNight, string? Description);

public enum RoomTypeError
{
    NotAuthorized,
    NotFound,
    InvalidName,
    InvalidCapacity,
    InvalidPrice,
    InvalidDescription,
    NameAlreadyUsed
}

public sealed record RoomTypeResult(bool Succeeded, RoomTypeError? Error, RoomTypeAdminDto? RoomType)
{
    public static RoomTypeResult Success(RoomTypeAdminDto roomType) => new(true, null, roomType);

    public static RoomTypeResult Failure(RoomTypeError error) => new(false, error, null);
}
