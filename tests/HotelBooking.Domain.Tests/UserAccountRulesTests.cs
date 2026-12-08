using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class UserAccountRulesTests
{
    [Theory]
    [InlineData("  Jean.Dupont@Example.COM ", "jean.dupont@example.com")]
    [InlineData("deja@minuscule.fr", "deja@minuscule.fr")]
    [InlineData(null, "")]
    public void NormalizeEmail_trims_and_lowercases(string? input, string expected)
        => UserAccountRules.NormalizeEmail(input).Should().Be(expected);

    [Theory]
    [InlineData("jean@example.com")]
    [InlineData("a.b+tag@sub.example.fr")]
    public void IsValidEmail_accepts_well_formed_addresses(string email)
        => UserAccountRules.IsValidEmail(email).Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("sans-arobase.fr")]
    [InlineData("@example.com")]
    [InlineData("jean@")]
    [InlineData("jean@localhost")]
    [InlineData("jean@example.")]
    [InlineData("jean@@example.com")]
    [InlineData("jean dupont@example.com")]
    public void IsValidEmail_rejects_malformed_addresses(string email)
        => UserAccountRules.IsValidEmail(email).Should().BeFalse();

    [Fact]
    public void IsValidEmail_rejects_addresses_longer_than_column()
    {
        var domain = "@example.com";
        var tooLong = new string('a', UserAccountRules.MaxEmailLength - domain.Length + 1) + domain;

        UserAccountRules.IsValidEmail(tooLong).Should().BeFalse();
        UserAccountRules.IsValidEmail(tooLong[1..]).Should().BeTrue();
    }

    [Theory]
    [InlineData(11, false)]   // sous la borne basse
    [InlineData(12, true)]    // borne basse
    [InlineData(128, true)]   // borne haute
    [InlineData(129, false)]  // au-dessus de la borne haute
    public void IsValidPassword_enforces_length_bounds(int length, bool expected)
        => UserAccountRules.IsValidPassword(new string('x', length)).Should().Be(expected);

    [Fact]
    public void IsValidPassword_rejects_null_and_empty()
    {
        UserAccountRules.IsValidPassword(null).Should().BeFalse();
        UserAccountRules.IsValidPassword(string.Empty).Should().BeFalse();
    }

    [Fact]
    public void Password_bounds_are_12_and_128()
    {
        UserAccountRules.MinPasswordLength.Should().Be(12);
        UserAccountRules.MaxPasswordLength.Should().Be(128);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Employee)]
    [InlineData(UserRole.Customer)]
    public void IsValidRole_accepts_defined_roles(UserRole role)
        => UserAccountRules.IsValidRole(role).Should().BeTrue();

    [Fact]
    public void IsValidRole_rejects_null_and_undefined_values()
    {
        UserAccountRules.IsValidRole(null).Should().BeFalse();
        UserAccountRules.IsValidRole((UserRole)42).Should().BeFalse();
    }

    [Theory]
    [InlineData(UserRole.Admin, true)]
    [InlineData(UserRole.Employee, true)]
    [InlineData(UserRole.Customer, false)]
    public void IsStaff_excludes_customers(UserRole role, bool expected)
        => UserAccountRules.IsStaff(role).Should().Be(expected);
}
