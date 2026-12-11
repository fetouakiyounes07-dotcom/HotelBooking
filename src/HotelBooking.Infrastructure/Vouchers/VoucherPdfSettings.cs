using QuestPDF.Infrastructure;

namespace HotelBooking.Infrastructure.Vouchers;

/// <summary>
/// Licence QuestPDF : édition Community, gratuite sous le seuil de chiffre d'affaires fixé par l'éditeur.
/// Appelée au démarrage (AddInfrastructure) ; idempotente et sûre en accès concurrent.
/// </summary>
public static class VoucherPdfSettings
{
    private static readonly object Gate = new();
    private static bool _configured;

    public static void Configure()
    {
        lock (Gate)
        {
            if (_configured)
            {
                return;
            }

            QuestPDF.Settings.License = LicenseType.Community;
            _configured = true;
        }
    }
}
