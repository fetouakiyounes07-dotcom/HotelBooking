using FluentAssertions;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class CustomerRulesTests
{
    [Theory]
    [InlineData("  Camille ", "Camille")]
    [InlineData(null, "")]
    public void NormalizeName_trims(string? input, string expected)
        => CustomerRules.NormalizeName(input).Should().Be(expected);

    [Theory]
    [InlineData("Camille")]
    [InlineData("  Jean-Pierre  ")]
    public void IsValidName_accepts_non_empty_names(string name)
        => CustomerRules.IsValidName(name).Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValidName_rejects_empty_names(string? name)
        => CustomerRules.IsValidName(name).Should().BeFalse();

    [Fact]
    public void IsValidName_enforces_column_length()
    {
        CustomerRules.IsValidName(new string('a', CustomerRules.MaxNameLength)).Should().BeTrue();
        CustomerRules.IsValidName(new string('a', CustomerRules.MaxNameLength + 1)).Should().BeFalse();
    }

    [Theory]
    [InlineData("  06 12 34 56 78 ", "06 12 34 56 78")]
    [InlineData(null, "")]
    public void NormalizePhone_trims(string? input, string expected)
        => CustomerRules.NormalizePhone(input).Should().Be(expected);

    [Theory]
    [InlineData("0612345678")]
    [InlineData("06 12 34 56 78")]
    [InlineData("+33 6 12 34 56 78")]
    [InlineData("+212 5 00 00 00 02")]
    [InlineData("(01) 23-45.67.89")]
    [InlineData("123456")]
    public void IsValidPhone_accepts_well_formed_numbers(string phone)
        => CustomerRules.IsValidPhone(phone).Should().BeTrue();

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("+1 (2) 3-4")]
    [InlineData("06 12 34 abc")]
    [InlineData("06+12345678")]
    [InlineData("++33612345678")]
    [InlineData("06/12/34/56/78")]
    public void IsValidPhone_rejects_malformed_numbers(string phone)
        => CustomerRules.IsValidPhone(phone).Should().BeFalse();

    [Fact]
    public void IsValidPhone_enforces_column_length()
    {
        CustomerRules.IsValidPhone(new string('1', CustomerRules.MaxPhoneLength)).Should().BeTrue();
        CustomerRules.IsValidPhone(new string('1', CustomerRules.MaxPhoneLength + 1)).Should().BeFalse();
    }
}
