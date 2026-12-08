using FluentAssertions;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class SpaRulesTests
{
    [Theory]
    [InlineData(14, false)]   // sous la borne basse
    [InlineData(15, true)]    // borne basse
    [InlineData(60, true)]
    [InlineData(240, true)]   // borne haute
    [InlineData(241, false)]  // au-dessus de la borne haute
    [InlineData(0, false)]
    [InlineData(-30, false)]
    public void IsValidDuration_enforces_bounds_15_to_240(int minutes, bool expected)
        => SpaRules.IsValidDuration(minutes).Should().Be(expected);

    [Fact]
    public void Duration_bounds_are_15_and_240()
    {
        SpaRules.MinDurationMinutes.Should().Be(15);
        SpaRules.MaxDurationMinutes.Should().Be(240);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("0.01")]
    [InlineData("85.50")]
    [InlineData("9999.99")]
    public void IsValidPrice_accepts_zero_and_positive_prices(string price)
        => SpaRules.IsValidPrice(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture))
            .Should().BeTrue();

    [Theory]
    [InlineData("-0.01")]
    [InlineData("-50")]
    public void IsValidPrice_rejects_negative_prices(string price)
        => SpaRules.IsValidPrice(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture))
            .Should().BeFalse();
}
