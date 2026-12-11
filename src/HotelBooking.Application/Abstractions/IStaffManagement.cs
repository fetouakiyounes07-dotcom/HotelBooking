using HotelBooking.Application.Common;
using HotelBooking.Application.Staff;

namespace HotelBooking.Application.Abstractions;

/// <summary>
/// Gestion des comptes du personnel, réservée aux administrateurs actifs (vérifié en base à chaque opération).
/// Aucune suppression : un compte se désactive et se réactive. Seuls les comptes Admin et Employé sont gérés ici.
/// </summary>
public interface IStaffManagement
{
    /// <summary>Liste paginée du personnel, filtrée par e-mail ou nom. Vide si non autorisé.</summary>
    Task<PagedResult<StaffMemberDto>> GetStaffAsync(
        int staffUserId, string? search, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<StaffResult> CreateAsync(int staffUserId, CreateStaffRequest request, CancellationToken cancellationToken = default);

    Task<StaffResult> SetActiveAsync(int staffUserId, int targetUserId, bool isActive, CancellationToken cancellationToken = default);
}
