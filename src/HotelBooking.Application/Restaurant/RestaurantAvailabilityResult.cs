using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Restaurant;

public sealed class RestaurantAvailabilityResult
{
    private RestaurantAvailabilityResult(IReadOnlyList<AvailableTableDto>? tables, RestaurantBookingError? error)
    {
        Tables = tables;
        Error = error;
    }

    /// <summary>
    /// Tables libres, de la plus petite à la plus grande (puis par nom). Liste vide si toutes sont prises.
    /// Null en cas de refus. Liste bornée par le nombre de tables : pas de pagination.
    /// </summary>
    public IReadOnlyList<AvailableTableDto>? Tables { get; }

    /// <summary>InvalidSlot, SlotInPast, InvalidPartySize ou NoTableLargeEnough. Null en cas de succès.</summary>
    public RestaurantBookingError? Error { get; }

    [MemberNotNullWhen(true, nameof(Tables))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => Tables is not null;

    public static RestaurantAvailabilityResult Success(IReadOnlyList<AvailableTableDto> tables)
        => new(tables ?? throw new ArgumentNullException(nameof(tables)), null);

    public static RestaurantAvailabilityResult Failure(RestaurantBookingError error) => new(null, error);
}
