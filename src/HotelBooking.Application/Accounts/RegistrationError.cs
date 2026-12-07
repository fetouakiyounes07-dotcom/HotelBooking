namespace HotelBooking.Application.Accounts;

public enum RegistrationError
{
    /// <summary>E-mail vide, mal formé ou trop long.</summary>
    InvalidEmail,
    /// <summary>Un compte utilise déjà cet e-mail (comparaison sur l'e-mail normalisé).</summary>
    EmailAlreadyUsed,
    /// <summary>Mot de passe absent ou plus court que UserAccountRules.MinPasswordLength.</summary>
    PasswordTooShort,
    /// <summary>Mot de passe plus long que UserAccountRules.MaxPasswordLength.</summary>
    PasswordTooLong,
    /// <summary>Prénom ou nom vide, ou plus long que CustomerRules.MaxNameLength.</summary>
    NameRequired,
    /// <summary>Téléphone refusé par CustomerRules.IsValidPhone.</summary>
    InvalidPhone
}
