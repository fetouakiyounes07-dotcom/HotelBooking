using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Web.Formatting;

namespace HotelBooking.Web.Tests;

public sealed class RestaurantDisplayFormatTests
{
    [Theory]
    [InlineData(1, "1 personne")]
    [InlineData(2, "2 personnes")]
    [InlineData(12, "12 personnes")]
    public void Persons_is_singular_or_plural(int count, string expected)
        => DisplayFormat.Persons(count).Should().Be(expected);

    [Theory]
    [InlineData(12, 0, "12:00 – 13:30")]
    [InlineData(19, 30, "19:30 – 21:00")]
    [InlineData(21, 0, "21:00 – 22:30")]
    public void RestaurantSlot_shows_start_and_end(int hour, int minute, string expected)
        => DisplayFormat.RestaurantSlot(new TimeOnly(hour, minute)).Should().Be(expected);

    [Theory]
    [InlineData(RestaurantBookingStatus.Confirmed, "Confirmée", "bg-success")]
    [InlineData(RestaurantBookingStatus.Cancelled, "Annulée", "bg-secondary")]
    public void Status_has_french_label_and_bootstrap_5_1_badge(RestaurantBookingStatus status, string label, string badge)
    {
        DisplayFormat.RestaurantStatus(status).Should().Be(label);
        DisplayFormat.RestaurantStatusBadge(status).Should().Be(badge);
    }

    [Fact]
    public void Every_status_has_a_label_and_a_badge()
    {
        foreach (var status in Enum.GetValues<RestaurantBookingStatus>())
        {
            DisplayFormat.RestaurantStatus(status).Should().NotBe(status.ToString());
            DisplayFormat.RestaurantStatusBadge(status).Should().NotBe("bg-light text-dark");
        }
    }
}
