using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Application.Common;
using HotelBooking.Application.Dashboard;
using HotelBooking.Application.Staff;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Wpf.Tests;

/// <summary>Indicateurs du tableau de bord renvoyés tels quels. ThrowOnLoad simule une panne technique.</summary>
public sealed class FakeDashboardQueries : IDashboardQueries
{
    public DashboardSummaryDto? Summary { get; set; }
    public int Calls { get; private set; }
    public Exception? ThrowOnLoad { get; set; }

    public Task<DashboardSummaryDto?> GetSummaryAsync(int staffUserId, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        return Task.FromResult(Summary);
    }
}

/// <summary>
/// Personnel en mémoire, avec les mêmes règles que le service réel : rôles, e-mail unique, auto-désactivation
/// et dernier administrateur. ThrowOnLoad simule une panne sur la liste.
/// </summary>
public sealed class FakeStaffManagement : IStaffManagement
{
    private readonly List<StaffMemberDto> _staff = new();
    private int _nextId = 1000;

    public int Calls { get; private set; }
    public Exception? ThrowOnLoad { get; set; }

    public StaffMemberDto AddStaff(int id, string firstName, string lastName, string email, UserRole role = UserRole.Employee, bool isActive = true)
    {
        var member = new StaffMemberDto(id, email, firstName, lastName, role, isActive, DateTime.UtcNow);
        _staff.Add(member);
        return member;
    }

    public Task<PagedResult<StaffMemberDto>> GetStaffAsync(
        int staffUserId, string? search, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        var term = StaffRules.NormalizeSearch(search);
        var matching = _staff
            .Where(m => term is null
                || m.Email.Contains(term, StringComparison.OrdinalIgnoreCase)
                || m.FirstName.Contains(term, StringComparison.OrdinalIgnoreCase)
                || m.LastName.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(m => m.LastName)
            .ThenBy(m => m.FirstName)
            .ThenBy(m => m.Id)
            .ToList();

        var currentPage = StaffRules.NormalizePage(page);
        var size = StaffRules.NormalizePageSize(pageSize);
        IReadOnlyList<StaffMemberDto> items = matching.Skip((currentPage - 1) * size).Take(size).ToList();
        return Task.FromResult(new PagedResult<StaffMemberDto>(items, currentPage, size, matching.Count));
    }

    public Task<StaffResult> CreateAsync(int staffUserId, CreateStaffRequest request, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (!StaffRules.IsStaffRole(request.Role))
        {
            return Task.FromResult(StaffResult.Failure(StaffError.InvalidRole));
        }

        var email = UserAccountRules.NormalizeEmail(request.Email);
        if (!UserAccountRules.IsValidEmail(email))
        {
            return Task.FromResult(StaffResult.Failure(StaffError.AccountRejected, UserAccountError.InvalidEmail));
        }

        if (_staff.Any(m => m.Email == email))
        {
            return Task.FromResult(StaffResult.Failure(StaffError.AccountRejected, UserAccountError.EmailAlreadyUsed));
        }

        if (!UserAccountRules.IsValidPassword(request.Password))
        {
            return Task.FromResult(StaffResult.Failure(StaffError.AccountRejected, UserAccountError.PasswordTooShort));
        }

        var member = new StaffMemberDto(_nextId++, email, request.FirstName, request.LastName, request.Role, true, DateTime.UtcNow);
        _staff.Add(member);
        return Task.FromResult(StaffResult.Success(member));
    }

    public Task<StaffResult> SetActiveAsync(int staffUserId, int targetUserId, bool isActive, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (StaffRules.IsSelfDeactivation(staffUserId, targetUserId, isActive))
        {
            return Task.FromResult(StaffResult.Failure(StaffError.CannotDeactivateOwnAccount));
        }

        var index = _staff.FindIndex(m => m.Id == targetUserId);
        if (index < 0)
        {
            return Task.FromResult(StaffResult.Failure(StaffError.NotFound));
        }

        var target = _staff[index];
        if (!isActive)
        {
            var otherAdmins = _staff.Count(m => m.Role == UserRole.Admin && m.IsActive && m.Id != targetUserId);
            if (!StaffRules.CanDeactivate(target.Role, target.IsActive, otherAdmins))
            {
                return Task.FromResult(StaffResult.Failure(StaffError.LastActiveAdmin));
            }
        }

        _staff[index] = target with { IsActive = isActive };
        return Task.FromResult(StaffResult.Success(_staff[index]));
    }
}
