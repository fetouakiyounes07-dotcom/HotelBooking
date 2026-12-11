using FluentAssertions;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class RoomBlockRulesTests
{
    private static readonly DateOnly Day = new(2044, 3, 1);

    [Fact]
    public void A_period_needs_at_least_one_night()
    {
        RoomBlockRules.IsValidPeriod(Day, Day.AddDays(1)).Should().BeTrue();
        RoomBlockRules.IsValidPeriod(Day, Day).Should().BeFalse();
        RoomBlockRules.IsValidPeriod(Day, Day.AddDays(-1)).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("Peinture", true)]
    public void The_reason_is_required(string? reason, bool expected)
        => RoomBlockRules.IsValidReason(reason).Should().Be(expected);

    [Fact]
    public void A_reason_is_capped_at_five_hundred_characters()
    {
        RoomBlockRules.IsValidReason(new string('r', RoomBlockRules.MaxReasonLength)).Should().BeTrue();
        RoomBlockRules.IsValidReason(new string('r', RoomBlockRules.MaxReasonLength + 1)).Should().BeFalse();
    }

    [Fact]
    public void The_reason_is_trimmed()
        => RoomBlockRules.NormalizeReason("  Peinture  ").Should().Be("Peinture");

    [Fact]
    public void Only_blocks_that_have_not_ended_can_be_removed()
    {
        RoomBlockRules.CanRemove(Day.AddDays(5), Day).Should().BeTrue();
        RoomBlockRules.CanRemove(Day, Day).Should().BeFalse();
        RoomBlockRules.CanRemove(Day.AddDays(-5), Day).Should().BeFalse();
    }
}
