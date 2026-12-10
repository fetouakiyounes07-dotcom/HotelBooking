using System.Text.RegularExpressions;
using FluentAssertions;
using HotelBooking.Web.Formatting;

namespace HotelBooking.Web.Tests;

/// <summary>Pages Spa et Category : un tarif nul s'affiche « Sur demande », jamais « 0,00 ».</summary>
public sealed class SpaPriceDisplayTests
{
    [Theory]
    [InlineData("0")]
    [InlineData("0.00")]
    public void SpaPrice_zero_is_on_request(string price)
    {
        var text = DisplayFormat.SpaPrice(decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture));

        text.Should().Be("Sur demande");
        text.Should().NotContain("0,00");
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("85.50")]
    public void SpaPrice_positive_is_shown_in_dirhams(string price)
    {
        var amount = decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);

        DisplayFormat.SpaPrice(amount).Should().Be(DisplayFormat.Dirhams(amount));
    }

    /// <summary>
    /// Garde-fou sur les vues du spa : tout tarif passe par SpaPrice (jamais Euros directement)
    /// et aucun texte n'écrit « 0,00 ».
    /// </summary>
    [Fact]
    public void Spa_views_format_prices_only_through_SpaPrice()
    {
        var views = Directory.GetFiles(Path.Combine(FindRepositoryRoot(), "src", "HotelBooking.Web", "Views", "Spa"), "*.cshtml");
        views.Should().NotBeEmpty();

        foreach (var view in views)
        {
            var source = File.ReadAllText(view);
            source.Should().NotContain("DisplayFormat.Euros", $"{Path.GetFileName(view)} doit utiliser DisplayFormat.SpaPrice");
            Regex.IsMatch(source, @"0,00").Should().BeFalse($"{Path.GetFileName(view)} ne doit pas afficher « 0,00 »");
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "HotelBooking.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("HotelBooking.sln introuvable.");
    }
}
