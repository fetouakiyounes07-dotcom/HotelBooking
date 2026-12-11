using FluentAssertions;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class PaymentRulesTests
{
    [Theory]
    [InlineData(0.01, true)]
    [InlineData(100000, true)]
    [InlineData(0, false)]
    [InlineData(-5, false)]
    [InlineData(100000.01, false)]
    [InlineData(12.345, false)]
    public void Amounts_are_positive_capped_and_have_at_most_two_decimals(double amount, bool expected)
        => PaymentRules.IsValidAmount((decimal)amount).Should().Be(expected);

    [Fact]
    public void References_are_optional_and_capped()
    {
        PaymentRules.IsValidReference(null).Should().BeTrue();
        PaymentRules.IsValidReference(new string('r', PaymentRules.MaxReferenceLength)).Should().BeTrue();
        PaymentRules.IsValidReference(new string('r', PaymentRules.MaxReferenceLength + 1)).Should().BeFalse();
    }

    [Fact]
    public void The_balance_is_the_total_minus_what_was_paid()
    {
        PaymentRules.Balance(300m, 120m).Should().Be(180m);
        PaymentRules.HasBalance(300m, 300m).Should().BeFalse();
        PaymentRules.HasBalance(300m, 299.99m).Should().BeTrue();
    }

    [Theory]
    [InlineData(50, 180, true)]
    [InlineData(180, 180, true)]
    [InlineData(181, 180, false)]
    [InlineData(10, 0, false)]
    public void A_payment_cannot_exceed_the_balance_and_nothing_is_payable_at_zero(decimal amount, decimal balance, bool expected)
        => PaymentRules.IsWithinBalance(amount, balance).Should().Be(expected);

    [Fact]
    public void Constants_match_the_brief()
    {
        PaymentRules.MaxAmount.Should().Be(100000m);
        PaymentRules.DueWindowDays.Should().Be(7);
    }
}
