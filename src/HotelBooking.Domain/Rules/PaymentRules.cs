namespace HotelBooking.Domain.Rules;

/// <summary>Règles des paiements d'une réservation. Montants en euros, deux décimales au plus.</summary>
public static class PaymentRules
{
    /// <summary>Montant maximal d'un seul paiement.</summary>
    public const decimal MaxAmount = 100_000m;

    public const int MaxReferenceLength = 100;

    /// <summary>Fenêtre, en jours, au-delà de laquelle un solde impayé n'entre pas dans les alertes.</summary>
    public const int DueWindowDays = 7;

    /// <summary>Montant strictement positif, plafonné, avec au plus deux décimales.</summary>
    public static bool IsValidAmount(decimal amount)
        => amount > 0m && amount <= MaxAmount && decimal.Round(amount, 2) == amount;

    /// <summary>Référence facultative (numéro de transaction, chèque...), au plus MaxReferenceLength caractères.</summary>
    public static bool IsValidReference(string? reference)
        => reference is null || reference.Trim().Length <= MaxReferenceLength;

    public static decimal Balance(decimal total, decimal paid) => total - paid;

    /// <summary>Un paiement ne peut pas dépasser le solde restant, et il n'y a rien à payer si le solde est nul.</summary>
    public static bool IsWithinBalance(decimal amount, decimal balance) => balance > 0m && amount <= balance;

    public static bool HasBalance(decimal total, decimal paid) => Balance(total, paid) > 0m;
}
