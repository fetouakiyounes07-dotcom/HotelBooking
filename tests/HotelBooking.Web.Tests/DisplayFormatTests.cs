using System.Text.RegularExpressions;
using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Web.Formatting;

namespace HotelBooking.Web.Tests;

public sealed class DisplayFormatTests
{
    private static readonly Lazy<string> BootstrapCss = new(() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assets", "bootstrap.min.css")));

    public static TheoryData<ReservationStatus> AllStatuses()
    {
        var data = new TheoryData<ReservationStatus>();
        foreach (var status in Enum.GetValues<ReservationStatus>())
        {
            data.Add(status);
        }
        return data;
    }

    [Fact]
    public void Status_Pending_IsEnAttente()
        => DisplayFormat.Status(ReservationStatus.Pending).Should().Be("En attente");

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void Status_HasFrenchLabel_ForEveryStatus(ReservationStatus status)
        => DisplayFormat.Status(status).Should().NotBeNullOrWhiteSpace()
            .And.NotBe(status.ToString(), "chaque statut doit avoir un libellé français explicite");

    [Theory]
    [MemberData(nameof(AllStatuses))]
    public void StatusBadge_OnlyUsesClassesDefinedByTheBundledBootstrap(ReservationStatus status)
    {
        var classes = DisplayFormat.StatusBadge(status).Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // Un badge sans classe de fond affiche son texte blanc sur fond blanc : le statut paraît vide.
        classes.Should().Contain(c => c.StartsWith("bg-", StringComparison.Ordinal));
        foreach (var cssClass in classes)
        {
            Regex.IsMatch(BootstrapCss.Value, $@"\.{Regex.Escape(cssClass)}\s*\{{")
                .Should().BeTrue($"la classe « {cssClass} » doit exister dans le Bootstrap embarqué");
        }
    }
}
