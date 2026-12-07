namespace HotelBooking.Application.Accounts;

public enum UserAccountError
{
    /// <summary>E-mail vide, mal formé ou trop long.</summary>
    InvalidEmail,
    /// <summary>Un compte utilise déjà cet e-mail (comparaison sur l'e-mail normalisé).</summary>
    EmailAlreadyUsed,
    /// <summary>Mot de passe absent ou plus court que UserAccountRules.MinPasswordLength.</summary>
    PasswordTooShort,
    /// <summary>Mot de passe plus long que UserAccountRules.MaxPasswordLength.</summary>
    PasswordTooLong,
    /// <summary>Rôle absent ou hors de l'enum UserRole.</summary>
    RoleRequired,
    /// <summary>Prénom ou nom vide, ou de plus de 100 caractères (taille des colonnes).</summary>
    NameRequired
}
