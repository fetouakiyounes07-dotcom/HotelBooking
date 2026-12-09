using FluentAssertions;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class RestaurantBookingReferenceTests
{
    [Theory]
    [InlineData(2027, 1, "RB-2027-0001")]
    [InlineData(2027, 42, "RB-2027-0042")]
    [InlineData(2030, 9999, "RB-2030-9999")]
    public void Format_pads_year_and_sequence_to_four_digits(int year, int sequence, string expected)
    {
        var reference = RestaurantBookingReference.Format(year, sequence);

        reference.Should().Be(expected);
        reference.Should().HaveLength(RestaurantBookingReference.Length);
    }

    [Fact]
    public void Has_the_same_length_as_room_references()
        => RestaurantBookingReference.Length.Should().Be(ReservationReference.Length);

    [Fact]
    public void Prefix_is_code_and_year()
        => RestaurantBookingReference.Prefix(2027).Should().Be("RB-2027-");

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void Format_rejects_sequence_out_of_range(int sequence)
        => FluentActions.Invoking(() => RestaurantBookingReference.Format(2027, sequence))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void Prefix_rejects_year_out_of_range(int year)
        => FluentActions.Invoking(() => RestaurantBookingReference.Prefix(year))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void TryParse_reads_a_formatted_reference()
    {
        RestaurantBookingReference.TryParse("RB-2027-0042", out var year, out var sequence).Should().BeTrue();

        year.Should().Be(2027);
        sequence.Should().Be(42);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("HB-2027-0042")]    // référence de chambre
    [InlineData("RB-2027-42")]      // numéro non complété
    [InlineData("rb-2027-0042")]    // casse
    [InlineData("RB-2027_0042")]    // mauvais séparateur
    [InlineData("RB-20A7-0042")]    // année non numérique
    [InlineData("RB-2027-0000")]    // numéro nul
    [InlineData("RB-2027-00042")]   // trop long
    public void TryParse_rejects_malformed_references(string? reference)
        => RestaurantBookingReference.TryParse(reference, out _, out _).Should().BeFalse();

    [Fact]
    public void Room_references_reject_restaurant_references()
        => ReservationReference.TryParse("RB-2027-0042", out _, out _).Should().BeFalse();
}
