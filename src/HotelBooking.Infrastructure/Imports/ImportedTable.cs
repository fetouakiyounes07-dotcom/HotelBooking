using HotelBooking.Application.Imports;

namespace HotelBooking.Infrastructure.Imports;

/// <summary>Une ligne lue dans le fichier, avec son numéro de ligne (1 = en-tête) et ses cellules en texte brut.</summary>
public sealed record ImportedRow(int Line, IReadOnlyList<string> Cells);

/// <summary>
/// Contenu lu d'un fichier. CellIssues signale les cellules qui ne peuvent pas être lues telles quelles
/// (formules Excel, par exemple) : l'import est alors refusé.
/// </summary>
public sealed record ImportedTable(
    IReadOnlyList<string> Headers,
    IReadOnlyList<ImportedRow> Rows,
    IReadOnlyList<RoomImportIssue> CellIssues);
