using System.Data;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Application.Common;
using HotelBooking.Application.Staff;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Staff;

/// <summary>
/// Comptes du personnel réservés aux administrateurs. La création délègue la validation et le hachage à
/// IUserAccountService, après le contrôle d'accès. La désactivation se fait dans une transaction Serializable,
/// pour que deux désactivations simultanées ne puissent pas éteindre les deux derniers administrateurs.
/// Journaux : identifiants et codes uniquement.
/// </summary>
public sealed class StaffManagement : IStaffManagement
{
    private readonly HotelDbContext _db;
    private readonly IUserAccountService _accounts;
    private readonly ILogger<StaffManagement> _logger;

    public StaffManagement(HotelDbContext db, IUserAccountService accounts, ILogger<StaffManagement> logger)
    {
        _db = db;
        _accounts = accounts;
        _logger = logger;
    }

    public async Task<PagedResult<StaffMemberDto>> GetStaffAsync(
        int staffUserId, string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var currentPage = StaffRules.NormalizePage(page);
        var size = StaffRules.NormalizePageSize(pageSize);
        if (!await IsAdminAsync(staffUserId, cancellationToken))
        {
            return PagedResult<StaffMemberDto>.Empty(currentPage, size);
        }

        var staffRoles = new[] { UserRole.Admin, UserRole.Employee };
        var query = _db.Users.AsNoTracking().Where(u => staffRoles.Contains(u.Role));

        var term = StaffRules.NormalizeSearch(search);
        if (term is not null)
        {
            query = query.Where(u => u.Email.Contains(term) || u.FirstName.Contains(term) || u.LastName.Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .ThenBy(u => u.Id)
            .Skip((currentPage - 1) * size)
            .Take(size)
            .Select(u => new StaffMemberDto(u.Id, u.Email, u.FirstName, u.LastName, u.Role, u.IsActive, u.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return new PagedResult<StaffMemberDto>(items, currentPage, size, total);
    }

    public async Task<StaffResult> CreateAsync(int staffUserId, CreateStaffRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await IsAdminAsync(staffUserId, cancellationToken))
        {
            return StaffResult.Failure(StaffError.NotAuthorized);
        }

        if (!StaffRules.IsStaffRole(request.Role))
        {
            return StaffResult.Failure(StaffError.InvalidRole);
        }

        var account = await _accounts.CreateAsync(
            new CreateUserRequest(request.Email, request.Password, request.FirstName, request.LastName, request.Role),
            cancellationToken);
        if (!account.Succeeded || account.User is null)
        {
            _logger.LogInformation(
                "Création d'un compte du personnel refusée par le compte {StaffUserId} : {Reason}", staffUserId, account.Error);
            return StaffResult.Failure(StaffError.AccountRejected, account.Error);
        }

        _logger.LogInformation(
            "Compte {UserId} créé par le compte {StaffUserId} avec le rôle {Role}", account.User.Id, staffUserId, account.User.Role);
        return StaffResult.Success(ToMember(account.User));
    }

    public async Task<StaffResult> SetActiveAsync(
        int staffUserId, int targetUserId, bool isActive, CancellationToken cancellationToken = default)
    {
        if (!await IsAdminAsync(staffUserId, cancellationToken))
        {
            return StaffResult.Failure(StaffError.NotAuthorized);
        }

        if (StaffRules.IsSelfDeactivation(staffUserId, targetUserId, isActive))
        {
            _logger.LogInformation("Désactivation refusée : le compte {UserId} tente de se désactiver lui-même", staffUserId);
            return StaffResult.Failure(StaffError.CannotDeactivateOwnAccount);
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        var target = await _db.Users.FirstOrDefaultAsync(u => u.Id == targetUserId, cancellationToken);
        if (target is null || !UserAccountRules.IsStaff(target.Role))
        {
            return StaffResult.Failure(StaffError.NotFound);
        }

        if (target.IsActive == isActive)
        {
            return StaffResult.Success(ToMember(target));
        }

        if (!isActive)
        {
            var otherActiveAdmins = await _db.Users.CountAsync(
                u => u.Role == UserRole.Admin && u.IsActive && u.Id != targetUserId, cancellationToken);
            if (!StaffRules.CanDeactivate(target.Role, target.IsActive, otherActiveAdmins))
            {
                _logger.LogInformation("Désactivation refusée : le compte {UserId} est le dernier administrateur actif", targetUserId);
                return StaffResult.Failure(StaffError.LastActiveAdmin);
            }
        }

        target.IsActive = isActive;
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        _logger.LogInformation(
            "Compte du personnel {UserId} {Action} par le compte {StaffUserId}",
            targetUserId, isActive ? "réactivé" : "désactivé", staffUserId);
        return StaffResult.Success(ToMember(target));
    }

    private async Task<bool> IsAdminAsync(int staffUserId, CancellationToken cancellationToken)
        => await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);

    private static StaffMemberDto ToMember(User user)
        => new(user.Id, user.Email, user.FirstName, user.LastName, user.Role, user.IsActive, user.CreatedAtUtc);

    private static StaffMemberDto ToMember(UserDto user)
        => new(user.Id, user.Email, user.FirstName, user.LastName, user.Role, user.IsActive, user.CreatedAtUtc);
}
