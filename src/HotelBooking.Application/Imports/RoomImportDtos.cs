namespace HotelBooking.Application.Imports;

/// <summary>Une erreur à corriger. Line 0 désigne le fichier entier (colonnes absentes, etc.).</summary>
public sealed record RoomImportIssue(int Line, string Message);

public enum RoomImportStatus
{
    NotAuthorized,
    FileUnreadable,
    Rejected,
    Imported
}

/// <summary>
/// Résultat d'un import. Rejected et FileUnreadable : aucune chambre n'a été créée ; Issues indique quoi corriger.
/// </summary>
public sealed record RoomImportOutcome(
    RoomImportStatus Status,
    int CreatedCount,
    string? FileMessage,
    IReadOnlyList<RoomImportIssue> Issues)
{
    public bool Succeeded => Status == RoomImportStatus.Imported;

    public static RoomImportOutcome NotAuthorized()
        => new(RoomImportStatus.NotAuthorized, 0, null, Array.Empty<RoomImportIssue>());

    public static RoomImportOutcome Unreadable(string message)
        => new(RoomImportStatus.FileUnreadable, 0, message, Array.Empty<RoomImportIssue>());

    public static RoomImportOutcome Rejected(IReadOnlyList<RoomImportIssue> issues)
        => new(RoomImportStatus.Rejected, 0, null, issues);

    public static RoomImportOutcome Imported(int createdCount)
        => new(RoomImportStatus.Imported, createdCount, null, Array.Empty<RoomImportIssue>());
}
