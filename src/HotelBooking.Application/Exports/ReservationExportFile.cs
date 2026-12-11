namespace HotelBooking.Application.Exports;

/// <summary>Export prêt à être téléchargé : nom de fichier, type MIME et contenu.</summary>
public sealed record ReservationExportFile(string FileName, string ContentType, byte[] Content);
