namespace HotelBooking.Domain.Rules;

/// <summary>Règles d'un type de chambre saisi par le personnel : nom, capacité, tarif et description.</summary>
public static class RoomTypeRules
{
    public const int MaxNameLength = 100;
    public const int MinCapacity = 1;
    public const int MaxCapacity = 10;
    public const int MaxDescriptionLength = 1000;

    /// <summary>Tarif maximal accepté par nuit, en euros.</summary>
    public const decimal MaxPricePerNight = 10_000m;

    /// <summary>Nom valide : de 1 à MaxNameLength caractères une fois les espaces retirés.</summary>
    public static bool IsValidName(string? name)
        => name is not null && name.Trim().Length is >= 1 and <= MaxNameLength;

    public static string NormalizeName(string name) => name.Trim();

    public static bool IsValidCapacity(int capacity)
        => capacity is >= MinCapacity and <= MaxCapacity;

    /// <summary>Tarif strictement positif, plafonné, avec au plus deux décimales (centimes).</summary>
    public static bool IsValidPrice(decimal price)
        => price > 0m && price <= MaxPricePerNight && decimal.Round(price, 2) == price;

    /// <summary>Description facultative, vide ou de MaxDescriptionLength caractères au plus.</summary>
    public static bool IsValidDescription(string? description)
        => description is null || description.Trim().Length <= MaxDescriptionLength;
}
