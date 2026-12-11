using HotelBooking.Domain.Enums;

namespace HotelBooking.Infrastructure.Exports;

/// <summary>Libellés français des statuts, pour les exports.</summary>
internal static class ExportLabels
{
    public static string Status(ReservationStatus status) => status switch
    {
        ReservationStatus.Pending => "En attente",
        ReservationStatus.Confirmed => "Confirmée",
        ReservationStatus.CheckedIn => "Séjour en cours",
        ReservationStatus.CheckedOut => "Séjour terminé",
        ReservationStatus.Cancelled => "Annulée",
        ReservationStatus.NoShow => "Non présenté",
        _ => status.ToString()
    };
}
