using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class SpaBookingRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    [Fact]
    public void IsNotInPast_accepts_today()
        => SpaBookingRules.IsNotInPast(Today, Today).Should().BeTrue();

    [Fact]
    public void IsNotInPast_accepts_future_dates()
        => SpaBookingRules.IsNotInPast(Today.AddDays(1), Today).Should().BeTrue();

    [Fact]
    public void IsNotInPast_rejects_yesterday()
        => SpaBookingRules.IsNotInPast(Today.AddDays(-1), Today).Should().BeFalse();

    [Theory]
    [InlineData("08:59", false)]  // juste avant l'ouverture
    [InlineData("09:00", true)]   // ouverture, incluse
    [InlineData("14:30", true)]
    [InlineData("19:30", true)]   // dernier départ, inclus
    [InlineData("19:31", false)]  // juste après le dernier départ
    [InlineData("00:00", false)]
    [InlineData("23:59", false)]
    public void IsWithinOpeningHours_accepts_09_00_to_19_30_inclusive(string time, bool expected)
        => SpaBookingRules.IsWithinOpeningHours(TimeOnly.Parse(time, System.Globalization.CultureInfo.InvariantCulture))
            .Should().Be(expected);

    [Fact]
    public void Opening_hours_are_09_00_and_19_30()
    {
        SpaBookingRules.OpeningTime.Should().Be(new TimeOnly(9, 0));
        SpaBookingRules.ClosingTime.Should().Be(new TimeOnly(19, 30));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(500, true)]   // limite, incluse
    [InlineData(501, false)]
    public void IsValidNotes_limits_notes_to_500_characters(int length, bool expected)
        => SpaBookingRules.IsValidNotes(new string('a', length)).Should().Be(expected);

    [Fact]
    public void IsValidNotes_accepts_missing_notes()
        => SpaBookingRules.IsValidNotes(null).Should().BeTrue();

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("  Allergie aux noix  ", "Allergie aux noix")]
    public void NormalizeNotes_trims_and_drops_blank_notes(string? notes, string? expected)
        => SpaBookingRules.NormalizeNotes(notes).Should().Be(expected);

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void CanBeRequested_only_for_active_services(bool isActive, bool expected)
        => SpaBookingRules.CanBeRequested(new SpaService { IsActive = isActive }).Should().Be(expected);

    [Fact]
    public void New_request_is_pending()
        => new SpaBookingRequest().Status.Should().Be(SpaRequestStatus.Pending);
}
