using HotelBooking.Domain.Rules;

namespace HotelBooking.Infrastructure.Persistence;

/// <summary>
/// Constantes partagées par les données de test (HasData).
/// Valeurs fixes uniquement : aucune date courante, pour garder des migrations stables.
/// Aucun compte utilisateur n'est semé : le premier administrateur est créé par une commande dédiée.
/// </summary>
internal static class SeedData
{
    public static readonly DateTime CreatedAtUtc = new(2026, 11, 1, 9, 0, 0, DateTimeKind.Utc);

    public const int RoomTypeSimpleId = 1;
    public const int RoomTypeDoubleId = 2;
    public const int RoomTypeSuiteId = 3;

    public const decimal SimplePrice = 75.00m;
    public const decimal DoublePrice = 110.00m;
    public const decimal SuitePrice = 220.00m;

    // Identifiants des catégories du spa (le contenu est dans les configurations EF).
    public const int SpaMassagesId = 1;
    public const int SpaHammamsId = 2;
    public const int SpaFaceBodyId = 3;
    public const int SpaHairBeautyId = 4;
    public const int SpaSportsId = 5;

    /// <summary>Montant figé : tarif de nuit × nombre de nuits, via la règle unique du domaine.</summary>
    public static decimal Total(decimal nightlyPrice, DateOnly checkIn, DateOnly checkOut)
        => ReservationRules.ComputeTotal(nightlyPrice, checkIn, checkOut);
}
