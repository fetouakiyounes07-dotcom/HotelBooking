using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class StaffRulesTests
{
    [Theory]
    [InlineData(0, 1)]
    [InlineData(-3, 1)]
    [InlineData(2, 2)]
    public void Pages_start_at_one(int page, int expected)
        => StaffRules.NormalizePage(page).Should().Be(expected);

    [Theory]
    [InlineData(0, 20)]
    [InlineData(15, 15)]
    [InlineData(500, 100)]
    public void Page_sizes_are_defaulted_and_capped(int size, int expected)
        => StaffRules.NormalizePageSize(size).Should().Be(expected);

    [Fact]
    public void Blank_search_is_null_and_long_search_is_truncated()
    {
        StaffRules.NormalizeSearch("   ").Should().BeNull();
        StaffRules.NormalizeSearch("  Martin  ").Should().Be("Martin");
        StaffRules.NormalizeSearch(new string('a', StaffRules.MaxSearchLength + 10)).Should().HaveLength(StaffRules.MaxSearchLength);
    }

    [Theory]
    [InlineData(UserRole.Admin, true)]
    [InlineData(UserRole.Employee, true)]
    [InlineData(UserRole.Customer, false)]
    public void Only_staff_roles_can_be_assigned(UserRole role, bool expected)
        => StaffRules.IsStaffRole(role).Should().Be(expected);

    [Fact]
    public void Deactivating_yourself_is_refused_but_reactivating_is_not()
    {
        StaffRules.IsSelfDeactivation(1, 1, isActive: false).Should().BeTrue();
        StaffRules.IsSelfDeactivation(1, 1, isActive: true).Should().BeFalse();
        StaffRules.IsSelfDeactivation(1, 2, isActive: false).Should().BeFalse();
    }

    [Fact]
    public void The_last_active_administrator_cannot_be_deactivated()
    {
        StaffRules.CanDeactivate(UserRole.Admin, isActive: true, otherActiveAdmins: 0).Should().BeFalse();
        StaffRules.CanDeactivate(UserRole.Admin, isActive: true, otherActiveAdmins: 1).Should().BeTrue();
        StaffRules.CanDeactivate(UserRole.Employee, isActive: true, otherActiveAdmins: 0).Should().BeTrue();
        StaffRules.CanDeactivate(UserRole.Admin, isActive: false, otherActiveAdmins: 0).Should().BeTrue();
    }
}
