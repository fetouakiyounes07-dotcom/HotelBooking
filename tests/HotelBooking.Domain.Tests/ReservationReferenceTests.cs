using FluentAssertions;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class ReservationReferenceTests
{
    [Theory]
    [InlineData(2027, 1, "HB-2027-0001")]
    [InlineData(2027, 42, "HB-2027-0042")]
    [InlineData(2030, 9999, "HB-2030-9999")]
    public void Format_pads_year_and_sequence_to_four_digits(int year, int sequence, string expected)
    {
        var reference = ReservationReference.Format(year, sequence);

        reference.Should().Be(expected);
        reference.Should().HaveLength(ReservationReference.Length);
    }

    [Fact]
    public void Prefix_is_code_and_year()
        => ReservationReference.Prefix(2027).Should().Be("HB-2027-");

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void Format_rejects_sequence_out_of_range(int sequence)
        => FluentActions.Invoking(() => ReservationReference.Format(2027, sequence))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void Prefix_rejects_year_out_of_range(int year)
        => FluentActions.Invoking(() => ReservationReference.Prefix(year))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void TryParse_reads_a_formatted_reference()
    {
        ReservationReference.TryParse("HB-2027-0042", out var year, out var sequence).Should().BeTrue();

        year.Should().Be(2027);
        sequence.Should().Be(42);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("HB-2027-42")]      // numéro non complété
    [InlineData("XX-2027-0042")]    // mauvais code
    [InlineData("hb-2027-0042")]    // casse
    [InlineData("HB-2027_0042")]    // mauvais séparateur
    [InlineData("HB-20A7-0042")]    // année non numérique
    [InlineData("HB-2027-0000")]    // numéro nul
    [InlineData("HB-2027-00042")]   // trop long
    public void TryParse_rejects_malformed_references(string? reference)
        => ReservationReference.TryParse(reference, out _, out _).Should().BeFalse();
}
