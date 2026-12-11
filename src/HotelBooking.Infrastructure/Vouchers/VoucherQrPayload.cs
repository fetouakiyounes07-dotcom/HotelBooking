namespace HotelBooking.Infrastructure.Vouchers;

/// <summary>
/// Contenu du QR Code du bon : adresse publique de vérification de la réservation. Seule la référence figure
/// dans l'adresse ; aucune donnée personnelle, date ou montant n'y apparaît.
/// </summary>
public static class VoucherQrPayload
{
    public static string BuildLink(string publicBaseUrl, string reference)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(publicBaseUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        return $"{publicBaseUrl.TrimEnd('/')}/bon/{Uri.EscapeDataString(reference.Trim())}";
    }
}
