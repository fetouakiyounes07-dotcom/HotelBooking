using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class SpaRequestStatusRulesTests
{
    [Theory]
    [InlineData(SpaRequestStatus.Pending, SpaRequestStatus.Confirmed, SpaRequestActor.Staff)]
    [InlineData(SpaRequestStatus.Pending, SpaRequestStatus.Declined, SpaRequestActor.Staff)]
    [InlineData(SpaRequestStatus.Pending, SpaRequestStatus.Cancelled, SpaRequestActor.Customer)]
    public void Allowed_transitions(SpaRequestStatus from, SpaRequestStatus to, SpaRequestActor actor)
        => SpaRequestStatusRules.CanTransition(from, to, actor).Should().BeTrue();

    [Theory]
    // Le client ne décide pas, le personnel n'annule pas à la place du client.
    [InlineData(SpaRequestStatus.Pending, SpaRequestStatus.Confirmed, SpaRequestActor.Customer)]
    [InlineData(SpaRequestStatus.Pending, SpaRequestStatus.Declined, SpaRequestActor.Customer)]
    [InlineData(SpaRequestStatus.Pending, SpaRequestStatus.Cancelled, SpaRequestActor.Staff)]
    // Une décision est définitive.
    [InlineData(SpaRequestStatus.Confirmed, SpaRequestStatus.Declined, SpaRequestActor.Staff)]
    [InlineData(SpaRequestStatus.Declined, SpaRequestStatus.Confirmed, SpaRequestActor.Staff)]
    [InlineData(SpaRequestStatus.Confirmed, SpaRequestStatus.Cancelled, SpaRequestActor.Customer)]
    [InlineData(SpaRequestStatus.Confirmed, SpaRequestStatus.Pending, SpaRequestActor.Staff)]
    // Une demande annulée ne revient pas.
    [InlineData(SpaRequestStatus.Cancelled, SpaRequestStatus.Confirmed, SpaRequestActor.Staff)]
    [InlineData(SpaRequestStatus.Cancelled, SpaRequestStatus.Pending, SpaRequestActor.Customer)]
    // Statut identique.
    [InlineData(SpaRequestStatus.Pending, SpaRequestStatus.Pending, SpaRequestActor.Staff)]
    [InlineData(SpaRequestStatus.Confirmed, SpaRequestStatus.Confirmed, SpaRequestActor.Staff)]
    public void Refused_transitions(SpaRequestStatus from, SpaRequestStatus to, SpaRequestActor actor)
        => SpaRequestStatusRules.CanTransition(from, to, actor).Should().BeFalse();

    [Fact]
    public void Exactly_three_transitions_are_allowed_among_all_combinations()
    {
        var allowed =
            from f in Enum.GetValues<SpaRequestStatus>()
            from t in Enum.GetValues<SpaRequestStatus>()
            from a in Enum.GetValues<SpaRequestActor>()
            where SpaRequestStatusRules.CanTransition(f, t, a)
            select (f, t, a);

        allowed.Should().BeEquivalentTo(new[]
        {
            (SpaRequestStatus.Pending, SpaRequestStatus.Confirmed, SpaRequestActor.Staff),
            (SpaRequestStatus.Pending, SpaRequestStatus.Declined, SpaRequestActor.Staff),
            (SpaRequestStatus.Pending, SpaRequestStatus.Cancelled, SpaRequestActor.Customer)
        });
    }

    [Theory]
    [InlineData(SpaRequestStatus.Confirmed, true)]
    [InlineData(SpaRequestStatus.Declined, true)]
    [InlineData(SpaRequestStatus.Pending, false)]
    [InlineData(SpaRequestStatus.Cancelled, false)]
    public void IsStaffDecision(SpaRequestStatus status, bool expected)
        => SpaRequestStatusRules.IsStaffDecision(status).Should().Be(expected);

    [Fact]
    public void Decline_reason_is_optional()
        => SpaRequestStatusRules.IsValidDeclineReason(null).Should().BeTrue();

    [Theory]
    [InlineData(300, true)]
    [InlineData(301, false)]
    public void Decline_reason_is_limited_to_300_characters(int length, bool expected)
        => SpaRequestStatusRules.IsValidDeclineReason(new string('x', length)).Should().Be(expected);

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Complet ce jour-là  ", "Complet ce jour-là")]
    public void NormalizeDeclineReason_trims_and_drops_blank(string? input, string? expected)
        => SpaRequestStatusRules.NormalizeDeclineReason(input).Should().Be(expected);
}
