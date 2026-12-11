namespace HotelBooking.Web.Models.VoucherCheck;

/// <summary>Données publiques d'un bon : référence, dates et statut. Aucune donnée personnelle.</summary>
public sealed record VoucherCheckViewModel(string Reference, DateOnly CheckIn, DateOnly CheckOut, string Status);
