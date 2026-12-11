using ClosedXML.Excel;
using HotelBooking.Application.Imports;

namespace HotelBooking.Infrastructure.Imports;

/// <summary>
/// Lecture de la première feuille d'un classeur (.xlsx). Les formules ne sont jamais évaluées : une cellule
/// qui en contient une est signalée et l'import est refusé. Les valeurs sont lues telles qu'affichées.
/// </summary>
public static class ExcelTableReader
{
    public static ImportedTable Read(byte[] content)
    {
        ArgumentNullException.ThrowIfNull(content);

        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        if (workbook.Worksheets.Count == 0)
        {
            return new ImportedTable(Array.Empty<string>(), Array.Empty<ImportedRow>(), Array.Empty<RoomImportIssue>());
        }

        var sheet = workbook.Worksheets.First();
        var firstRow = sheet.FirstRowUsed()?.RowNumber() ?? 1;
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 0;
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;

        var issues = new List<RoomImportIssue>();
        var records = new List<ImportedRow>();

        for (var row = firstRow; row <= lastRow; row++)
        {
            var cells = new List<string>(lastColumn);
            for (var column = 1; column <= lastColumn; column++)
            {
                var cell = sheet.Cell(row, column);
                if (cell.HasFormula)
                {
                    issues.Add(new RoomImportIssue(row, "une formule n'est pas autorisée dans le fichier"));
                    cells.Add(string.Empty);
                }
                else
                {
                    cells.Add(cell.GetFormattedString());
                }
            }

            if (cells.All(cell => string.IsNullOrWhiteSpace(cell)))
            {
                continue;
            }

            records.Add(new ImportedRow(row, cells));
        }

        if (records.Count == 0)
        {
            return new ImportedTable(Array.Empty<string>(), Array.Empty<ImportedRow>(), issues);
        }

        return new ImportedTable(records[0].Cells, records.Skip(1).ToList(), issues);
    }
}
