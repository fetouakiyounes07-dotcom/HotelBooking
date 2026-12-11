using HotelBooking.Domain.Enums;

namespace HotelBooking.Domain.Rules;

/// <summary>Règles de gestion des employés, écrites une seule fois.</summary>
public static class StaffRules
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 100;

    public static int NormalizePage(int page) => page < 1 ? 1 : page;

    public static int NormalizePageSize(int pageSize)
        => pageSize < 1 ? DefaultPageSize : Math.Min(pageSize, MaxPageSize);

    /// <summary>Texte de recherche nettoyé ; null si vide. Tronqué à MaxSearchLength.</summary>
    public static string? NormalizeSearch(string? search)
    {
        var text = (search ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return null;
        }

        return text.Length <= MaxSearchLength ? text : text[..MaxSearchLength];
    }

    /// <summary>Rôles qu'un administrateur peut attribuer depuis le back-office : Admin ou Employé, jamais Client.</summary>
    public static bool IsStaffRole(UserRole role) => UserAccountRules.IsStaff(role);

    /// <summary>Un administrateur ne peut pas désactiver son propre compte (il se couperait l'accès).</summary>
    public static bool IsSelfDeactivation(int actorId, int targetId, bool isActive) => !isActive && actorId == targetId;

    /// <summary>
    /// Désactiver un administrateur actif est refusé s'il ne reste aucun autre administrateur actif.
    /// Les autres comptes peuvent toujours être désactivés.
    /// </summary>
    public static bool CanDeactivate(UserRole role, bool isActive, int otherActiveAdmins)
        => !(role == UserRole.Admin && isActive && otherActiveAdmins == 0);
}
