namespace HotelBooking.Application.Vouchers;

/// <summary>Bon de réservation prêt à être téléchargé : nom de fichier et contenu PDF.</summary>
public sealed record ReservationVoucherFile(string FileName, byte[] Content);
