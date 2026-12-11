using HotelBooking.Application.Common;
using HotelBooking.Application.Customers;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Consultation des clients par le back-office (lecture seule). Réservée aux comptes Admin actifs,
/// vérifiés en base à chaque appel : un autre compte reçoit une page vide.
/// </summary>
public interface ICustomerBackOffice
{
    /// <summary>Recherche par nom, prénom ou e-mail (sans distinction de casse), triée par nom, paginée.</summary>
    Task<PagedResult<CustomerSummaryDto>> SearchAsync(
        int staffUserId, string? search, int page, int pageSize, CancellationToken cancellationToken = default);
}
