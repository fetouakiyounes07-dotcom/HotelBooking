using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Web.Formatting;

namespace HotelBooking.Web.Tests;

public sealed class SpaRequestDisplayFormatTests
{
    [Theory]
    [InlineData(SpaRequestStatus.Pending, "En attente de confirmation")]
    [InlineData(SpaRequestStatus.Confirmed, "Confirmée")]
    [InlineData(SpaRequestStatus.Declined, "Refusée")]
    [InlineData(SpaRequestStatus.Cancelled, "Annulée")]
    public void SpaStatus_is_in_french(SpaRequestStatus status, string expected)
        => DisplayFormat.SpaStatus(status).Should().Be(expected);

    [Theory]
    [InlineData(SpaRequestStatus.Pending, "bg-warning text-dark")]
    [InlineData(SpaRequestStatus.Confirmed, "bg-success")]
    [InlineData(SpaRequestStatus.Declined, "bg-danger")]
    [InlineData(SpaRequestStatus.Cancelled, "bg-secondary")]
    public void SpaStatusBadge_uses_bootstrap_5_1_classes(SpaRequestStatus status, string expected)
        => DisplayFormat.SpaStatusBadge(status).Should().Be(expected);

    [Fact]
    public void Every_status_has_a_label_and_a_badge()
    {
        foreach (var status in Enum.GetValues<SpaRequestStatus>())
        {
            DisplayFormat.SpaStatus(status).Should().NotBe(status.ToString());
            DisplayFormat.SpaStatusBadge(status).Should().NotBe("bg-light text-dark");
        }
    }

    [Theory]
    [InlineData(9, 0, "09:00")]
    [InlineData(14, 30, "14:30")]
    [InlineData(20, 0, "20:00")]
    public void Time_is_24_hour(int hour, int minute, string expected)
        => DisplayFormat.Time(new TimeOnly(hour, minute)).Should().Be(expected);
}
