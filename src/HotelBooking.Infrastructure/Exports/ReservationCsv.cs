using System.Globalization;
using System.Text;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Infrastructure.Exports;

/// <summary>
/// CSV des réservations : séparateur point-virgule (Excel en français), fins de ligne CRLF, UTF-8 avec BOM
/// pour que les accents s'affichent. Les champs suivent la RFC 4180 ; un champ qui commence par un caractère
/// de formule (= + - @ tabulation) reçoit une apostrophe, pour qu'un tableur ne l'exécute pas.
/// </summary>
internal static class ReservationCsv
{
    private const char Separator = ';';
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly string[] Headers =
    {
        "Référence", "Client", "Chambre", "Arrivée", "Départ", "Nuits", "Statut", "Montant total"
    };

    public static byte[] Build(IReadOnlyList<ReservationExportRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var text = new StringBuilder();
        AppendLine(text, Headers);

        foreach (var row in rows)
        {
            AppendLine(text, new[]
            {
                row.Reference,
                row.Client,
                row.Room,
                row.CheckIn.ToString("dd/MM/yyyy", French),
                row.CheckOut.ToString("dd/MM/yyyy", French),
                ReservationRules.CountNights(row.CheckIn, row.CheckOut).ToString(CultureInfo.InvariantCulture),
                ExportLabels.Status(row.Status),
                row.TotalAmount.ToString("0.00", French)
            });
        }

        var encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
        return encoding.GetPreamble().Concat(encoding.GetBytes(text.ToString())).ToArray();
    }

    private static void AppendLine(StringBuilder text, IEnumerable<string> fields)
    {
        text.Append(string.Join(Separator, fields.Select(Escape))).Append("\r\n");
    }

    private static string Escape(string value)
    {
        var safe = value.Length > 0 && "=+-@\t\r".Contains(value[0]) ? "'" + value : value;
        return safe.IndexOfAny(new[] { Separator, '"', '\r', '\n' }) >= 0
            ? "\"" + safe.Replace("\"", "\"\"") + "\""
            : safe;
    }
}
