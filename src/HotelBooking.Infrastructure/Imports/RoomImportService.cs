using System.Data;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Imports;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Imports;

/// <summary>
/// Import des chambres. Ordre des contrôles : administrateur, taille, lecture, en-têtes, nombre de lignes,
/// validation de chaque ligne (numéros uniques dans la base et dans le fichier, types existants, formules refusées).
/// Toute erreur annule tout l'import ; l'écriture finale se fait dans une transaction Serializable, avec une
/// nouvelle vérification des numéros.
/// Journaux : format, nombre de lignes et compte uniquement. Ni numéros, ni contenu du fichier.
/// </summary>
public sealed class RoomImportService : IRoomImportService
{
    private readonly HotelDbContext _db;
    private readonly ILogger<RoomImportService> _logger;

    public RoomImportService(HotelDbContext db, ILogger<RoomImportService> logger)
    {
        _db = db;
        _logger = logger;
    }

    private sealed record PlannedRoom(string Number, int Floor, int RoomTypeId, bool IsActive);

    public async Task<RoomImportOutcome> ImportAsync(
        int staffUserId, ImportFileFormat format, byte[] content, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(content);

        if (!await IsAdministratorAsync(staffUserId, cancellationToken))
        {
            _logger.LogWarning("Import des chambres refusé au compte {UserId} : accès réservé aux administrateurs", staffUserId);
            return RoomImportOutcome.NotAuthorized();
        }

        if (content.Length == 0 || content.Length > RoomImportRules.MaxFileBytes)
        {
            return RoomImportOutcome.Unreadable("Le fichier est vide ou dépasse 2 Mo.");
        }

        ImportedTable table;
        try
        {
            table = format switch
            {
                ImportFileFormat.Csv => CsvTableReader.Read(content),
                ImportFileFormat.Excel => ExcelTableReader.Read(content),
                _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Format d'import inconnu.")
            };
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not ArgumentOutOfRangeException)
        {
            // Le message d'exception peut contenir des fragments du fichier : seul le format est journalisé.
            _logger.LogWarning("Fichier d'import des chambres illisible ({Format}, {Bytes} octets)", format, content.Length);
            return RoomImportOutcome.Unreadable(
                "Le fichier ne peut pas être lu. Vérifiez qu'il s'agit d'un CSV ou d'un classeur Excel (.xlsx).");
        }

        var numberColumn = IndexOf(table.Headers, RoomImportRules.HeaderNumber);
        var floorColumn = IndexOf(table.Headers, RoomImportRules.HeaderFloor);
        var typeColumn = IndexOf(table.Headers, RoomImportRules.HeaderRoomType);
        var activeColumn = IndexOf(table.Headers, RoomImportRules.HeaderActive);

        var missing = new List<string>();
        if (numberColumn < 0) missing.Add("Numéro");
        if (floorColumn < 0) missing.Add("Étage");
        if (typeColumn < 0) missing.Add("Type de chambre");
        if (missing.Count > 0)
        {
            return RoomImportOutcome.Unreadable("Colonnes manquantes : " + string.Join(", ", missing) + ".");
        }

        if (table.Rows.Count == 0)
        {
            return RoomImportOutcome.Unreadable("Le fichier ne contient aucune chambre sous l'en-tête.");
        }

        if (table.Rows.Count > RoomImportRules.MaxRows)
        {
            return RoomImportOutcome.Unreadable($"Le fichier dépasse {RoomImportRules.MaxRows} lignes.");
        }

        var typeIds = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var roomType in await _db.RoomTypes.AsNoTracking().OrderBy(t => t.Id).ToListAsync(cancellationToken))
        {
            typeIds.TryAdd(RoomImportRules.NormalizeText(roomType.Name), roomType.Id);
        }

        var existingNumbers = (await _db.Rooms.AsNoTracking().Select(r => r.Number).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var issues = new List<RoomImportIssue>(table.CellIssues);
        var fileNumbers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var planned = new List<PlannedRoom>();

        foreach (var row in table.Rows)
        {
            var issuesBefore = issues.Count;
            var rawNumber = Cell(row, numberColumn);
            var rawFloor = Cell(row, floorColumn);
            var rawType = Cell(row, typeColumn);
            var rawActive = Cell(row, activeColumn);

            var number = RoomImportRules.NormalizeText(rawNumber);
            if (RoomImportRules.StartsWithFormula(rawNumber))
            {
                issues.Add(new RoomImportIssue(row.Line, "le numéro commence par un caractère de formule (non autorisé)"));
            }
            else if (!RoomImportRules.IsValidNumber(number))
            {
                issues.Add(new RoomImportIssue(row.Line, "numéro invalide : 1 à 10 caractères, lettres, chiffres ou tirets"));
            }
            else if (existingNumbers.Contains(number))
            {
                issues.Add(new RoomImportIssue(row.Line, $"le numéro {number} existe déjà"));
            }
            else if (!fileNumbers.Add(number))
            {
                issues.Add(new RoomImportIssue(row.Line, $"le numéro {number} est répété dans le fichier"));
            }

            if (!RoomImportRules.TryParseFloor(rawFloor, out var floor))
            {
                issues.Add(new RoomImportIssue(row.Line, $"étage invalide : nombre entier de {RoomImportRules.MinFloor} à {RoomImportRules.MaxFloor}"));
            }

            var typeName = RoomImportRules.NormalizeText(rawType);
            var typeId = 0;
            if (RoomImportRules.StartsWithFormula(rawType))
            {
                issues.Add(new RoomImportIssue(row.Line, "le type de chambre commence par un caractère de formule (non autorisé)"));
            }
            else if (typeName.Length == 0)
            {
                issues.Add(new RoomImportIssue(row.Line, "type de chambre manquant"));
            }
            else if (!typeIds.TryGetValue(typeName, out typeId))
            {
                issues.Add(new RoomImportIssue(row.Line, $"type de chambre inconnu : {typeName}"));
            }

            var isActive = true;
            if (activeColumn >= 0 && !RoomImportRules.TryParseActive(rawActive, out isActive))
            {
                issues.Add(new RoomImportIssue(row.Line, "actif : oui ou non attendu (vide = oui)"));
            }

            if (issues.Count == issuesBefore)
            {
                planned.Add(new PlannedRoom(number, floor, typeId, isActive));
            }
        }

        if (issues.Count > 0)
        {
            _logger.LogInformation(
                "Import des chambres refusé pour le compte {UserId} ({Format}) : {Count} erreur(s)", staffUserId, format, issues.Count);
            return RoomImportOutcome.Rejected(issues.OrderBy(issue => issue.Line).ToList());
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var numbers = planned.Select(p => p.Number).ToList();
        if (await _db.Rooms.AnyAsync(r => numbers.Contains(r.Number), cancellationToken))
        {
            return RoomImportOutcome.Rejected(new[]
            {
                new RoomImportIssue(0, "un numéro de ce fichier vient d'être créé ; relancez l'import")
            });
        }

        foreach (var room in planned)
        {
            _db.Rooms.Add(new Room
            {
                Number = room.Number,
                Floor = room.Floor,
                RoomTypeId = room.RoomTypeId,
                IsActive = room.IsActive
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Import de {Count} chambre(s) ({Format}) par le compte {UserId}", planned.Count, format, staffUserId);
        return RoomImportOutcome.Imported(planned.Count);
    }

    private async Task<bool> IsAdministratorAsync(int staffUserId, CancellationToken cancellationToken)
        => await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);

    private static int IndexOf(IReadOnlyList<string> headers, string normalizedName)
    {
        for (var index = 0; index < headers.Count; index++)
        {
            if (RoomImportRules.NormalizeHeader(headers[index]) == normalizedName)
            {
                return index;
            }
        }

        return -1;
    }

    private static string Cell(ImportedRow row, int index)
        => index >= 0 && index < row.Cells.Count ? row.Cells[index] : string.Empty;
}
