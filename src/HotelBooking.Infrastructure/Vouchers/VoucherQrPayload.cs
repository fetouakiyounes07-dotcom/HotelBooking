using System.Globalization;

namespace HotelBooking.Infrastructure.Vouchers;

/// <summary>
/// Contenu du QR Code du bon : référence et dates uniquement. Aucune donnée personnelle n'y figure.
/// </summary>
public static class VoucherQrPayload
{
    public const string Prefix = "HOTELBOOKING";

    public static string Build(string reference, DateOnly checkIn, DateOnly checkOut)
        => string.Join('|',
            Prefix,
            reference,
            checkIn.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            checkOut.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
}
