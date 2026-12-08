using FluentAssertions;
using HotelBooking.Web.Formatting;

namespace HotelBooking.Web.Tests;

public sealed class SpaDisplayFormatTests
{
    [Theory]
    [InlineData(15, "15 min")]
    [InlineData(45, "45 min")]
    [InlineData(60, "1 h")]
    [InlineData(75, "1 h 15")]
    [InlineData(90, "1 h 30")]
    [InlineData(65, "1 h 05")]
    [InlineData(240, "4 h")]
    public void Duration_is_readable_in_french(int minutes, string expected)
        => DisplayFormat.Duration(minutes).Should().Be(expected);

    [Theory]
    [InlineData(15, "PT15M")]
    [InlineData(90, "PT90M")]
    public void IsoDuration_is_valid_for_time_element(int minutes, string expected)
        => DisplayFormat.IsoDuration(minutes).Should().Be(expected);

    [Theory]
    [InlineData(0, "Aucune prestation pour le moment")]
    [InlineData(1, "1 prestation")]
    [InlineData(2, "2 prestations")]
    public void ServiceCount_agrees_in_number(int count, string expected)
        => DisplayFormat.ServiceCount(count).Should().Be(expected);
}
