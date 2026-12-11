using FluentAssertions;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class RoomImportRulesTests
{
    [Theory]
    [InlineData("101", true)]
    [InlineData("A-12", true)]
    [InlineData("  302 ", true)]
    [InlineData("", false)]
    [InlineData("-1", false)]
    [InlineData("10 1", false)]
    [InlineData("12345678901", false)]
    public void Room_numbers_are_short_and_simple(string number, bool expected)
    {
        RoomImportRules.IsValidNumber(number).Should().Be(expected);
    }

    [Theory]
    [InlineData("=1+1", true)]
    [InlineData("+cmd", true)]
    [InlineData("-1", true)]
    [InlineData("@SUM(A1)", true)]
    [InlineData("101", false)]
    [InlineData("", false)]
    public void Values_that_start_like_formulas_are_detected(string value, bool expected)
    {
        RoomImportRules.StartsWithFormula(value).Should().Be(expected);
    }

    [Theory]
    [InlineData("0", true, 0)]
    [InlineData(" 3 ", true, 3)]
    [InlineData("50", true, 50)]
    [InlineData("51", false, 0)]
    [InlineData("-1", false, 0)]
    [InlineData("abc", false, 0)]
    public void Floors_are_whole_numbers_within_the_database_range(string text, bool expected, int floor)
    {
        var parsed = RoomImportRules.TryParseFloor(text, out var value);

        parsed.Should().Be(expected);
        if (expected)
        {
            value.Should().Be(floor);
        }
    }

    [Theory]
    [InlineData("", true, true)]
    [InlineData("oui", true, true)]
    [InlineData("Non", true, false)]
    [InlineData("1", true, true)]
    [InlineData("FAUX", true, false)]
    [InlineData("peut-être", false, false)]
    public void Active_accepts_yes_no_words_and_defaults_to_yes(string text, bool expected, bool isActive)
    {
        var parsed = RoomImportRules.TryParseActive(text, out var value);

        parsed.Should().Be(expected);
        if (expected)
        {
            value.Should().Be(isActive);
        }
    }

    [Theory]
    [InlineData("Numéro", "numero")]
    [InlineData("Étage", "etage")]
    [InlineData("  Type de chambre ", "type de chambre")]
    [InlineData("ACTIF", "actif")]
    public void Headers_are_compared_without_case_accents_or_padding(string header, string normalized)
    {
        RoomImportRules.NormalizeHeader(header).Should().Be(normalized);
    }
}
