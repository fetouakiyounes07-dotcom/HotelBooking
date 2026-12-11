using ClosedXML.Excel;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Infrastructure.Exports;

/// <summary>Classeur Excel des réservations : en-tête en gras figé, dates et montants au format français.</summary>
internal static class ReservationExcel
{
    private static readonly string[] Headers =
    {
        "Référence", "Client", "Chambre", "Arrivée", "Départ", "Nuits", "Statut", "Montant total (€)"
    };

    public static byte[] Build(IReadOnlyList<ReservationExportRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Réservations");

        for (var column = 0; column < Headers.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = Headers[column];
        }

        sheet.Range(1, 1, 1, Headers.Length).Style.Font.Bold = true;

        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var line = index + 2;

            sheet.Cell(line, 1).Value = row.Reference;
            sheet.Cell(line, 2).Value = row.Client;
            sheet.Cell(line, 3).Value = row.Room;

            sheet.Cell(line, 4).Value = row.CheckIn.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(line, 4).Style.DateFormat.Format = "dd/mm/yyyy";
            sheet.Cell(line, 5).Value = row.CheckOut.ToDateTime(TimeOnly.MinValue);
            sheet.Cell(line, 5).Style.DateFormat.Format = "dd/mm/yyyy";

            sheet.Cell(line, 6).Value = ReservationRules.CountNights(row.CheckIn, row.CheckOut);
            sheet.Cell(line, 7).Value = ExportLabels.Status(row.Status);

            sheet.Cell(line, 8).Value = row.TotalAmount;
            sheet.Cell(line, 8).Style.NumberFormat.Format = "#,##0.00";
        }

        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
