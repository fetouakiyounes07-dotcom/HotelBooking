using FluentAssertions;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class RoomTypeRulesTests
{
    [Theory]
    [InlineData("Suite")]
    [InlineData("  Chambre vue mer  ")]
    public void Names_of_one_to_one_hundred_characters_are_valid(string name)
        => RoomTypeRules.IsValidName(name).Should().BeTrue();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_or_missing_names_are_refused(string? name)
        => RoomTypeRules.IsValidName(name).Should().BeFalse();

    [Fact]
    public void A_name_longer_than_one_hundred_characters_is_refused()
    {
        RoomTypeRules.IsValidName(new string('a', RoomTypeRules.MaxNameLength)).Should().BeTrue();
        RoomTypeRules.IsValidName(new string('a', RoomTypeRules.MaxNameLength + 1)).Should().BeFalse();
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(10, true)]
    [InlineData(0, false)]
    [InlineData(11, false)]
    public void Capacity_is_between_one_and_ten(int capacity, bool expected)
        => RoomTypeRules.IsValidCapacity(capacity).Should().Be(expected);

    [Theory]
    [InlineData(0.01, true)]
    [InlineData(129.50, true)]
    [InlineData(10000, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(10000.01, false)]
    [InlineData(12.345, false)]
    public void Price_is_positive_capped_and_has_at_most_two_decimals(double price, bool expected)
        => RoomTypeRules.IsValidPrice((decimal)price).Should().Be(expected);

    [Fact]
    public void Descriptions_are_optional_and_capped()
    {
        RoomTypeRules.IsValidDescription(null).Should().BeTrue();
        RoomTypeRules.IsValidDescription(new string('d', RoomTypeRules.MaxDescriptionLength)).Should().BeTrue();
        RoomTypeRules.IsValidDescription(new string('d', RoomTypeRules.MaxDescriptionLength + 1)).Should().BeFalse();
    }
}
