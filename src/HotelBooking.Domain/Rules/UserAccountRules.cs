using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Rules;

/// <summary>Règles des comptes utilisateurs, écrites une seule fois.</summary>
public static class UserAccountRules
{
    /// <summary>Longueur maximale de l'e-mail, alignée sur la colonne Users.Email.</summary>
    public const int MaxEmailLength = 256;

    public const int MinPasswordLength = 12;
    public const int MaxPasswordLength = 128;

    /// <summary>E-mail normalisé : espaces retirés, minuscules invariantes. Chaîne vide si null.</summary>
    public static string NormalizeEmail(string? email)
        => (email ?? string.Empty).Trim().ToLowerInvariant();

    /// <summary>
    /// Contrôle de forme minimal sur un e-mail normalisé : une seule arobase, partie locale et domaine non vides,
    /// un point dans le domaine, aucun espace, longueur dans la limite de la colonne.
    /// </summary>
    public static bool IsValidEmail(string normalizedEmail)
    {
        if (string.IsNullOrEmpty(normalizedEmail) || normalizedEmail.Length > MaxEmailLength)
        {
            return false;
        }

        if (normalizedEmail.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var at = normalizedEmail.IndexOf('@');
        if (at <= 0 || at != normalizedEmail.LastIndexOf('@'))
        {
            return false;
        }

        var domain = normalizedEmail[(at + 1)..];
        var dot = domain.LastIndexOf('.');
        return dot > 0 && dot < domain.Length - 1;
    }

    /// <summary>Mot de passe accepté : entre MinPasswordLength et MaxPasswordLength caractères, bornes incluses.</summary>
    public static bool IsValidPassword(string? password)
        => password is not null
           && password.Length >= MinPasswordLength
           && password.Length <= MaxPasswordLength;

    /// <summary>Rôle obligatoire : renseigné et défini dans UserRole.</summary>
    public static bool IsValidRole(UserRole? role)
        => role is { } value && Enum.IsDefined(value);

    /// <summary>Membre du personnel : administrateur ou employé (pas un client).</summary>
    public static bool IsStaff(UserRole role)
        => role is UserRole.Admin or UserRole.Employee;
}
