namespace HotelBooking.Application.Abstractions;

/// <summary>Lien entre un compte utilisateur et sa fiche client.</summary>
public interface ICustomerDirectory
{
    /// <summary>
    /// Identifiant de la fiche client rattachée au compte, ou null si le compte n'en a pas
    /// (administrateur, employé, ou fiche détachée).
    /// </summary>
    Task<int?> GetCustomerIdByUserIdAsync(int userId, CancellationToken cancellationToken = default);
}
