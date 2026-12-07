namespace HotelBooking.Web.Models;

/// <summary>
/// Barre de pagination réutilisable. RouteValues contient les filtres courants (query string) :
/// chaque lien les reprend tous et ne change que le numéro de page.
/// </summary>
public sealed class PagerViewModel
{
    /// <summary>Pages affichées de part et d'autre de la page courante.</summary>
    private const int Window = 2;

    public PagerViewModel(
        int page,
        int totalPages,
        string controller,
        string action,
        IReadOnlyDictionary<string, string> routeValues,
        string pageParameter = "page")
    {
        Page = page;
        TotalPages = totalPages;
        Controller = controller;
        Action = action;
        RouteValues = routeValues;
        PageParameter = pageParameter;
    }

    public int Page { get; }
    public int TotalPages { get; }
    public string Controller { get; }
    public string Action { get; }
    public IReadOnlyDictionary<string, string> RouteValues { get; }
    public string PageParameter { get; }

    public bool HasPrevious => Page > 1;
    public bool HasNext => Page < TotalPages;

    /// <summary>Pages à afficher : la première, la dernière et une fenêtre autour de la page courante ; null = ellipse.</summary>
    public IEnumerable<int?> VisiblePages()
    {
        int? previous = null;
        for (var page = 1; page <= TotalPages; page++)
        {
            var visible = page == 1 || page == TotalPages || Math.Abs(page - Page) <= Window;
            if (!visible)
            {
                continue;
            }

            if (previous is { } last && page - last > 1)
            {
                yield return null;
            }

            yield return page;
            previous = page;
        }
    }

    /// <summary>Filtres courants avec le numéro de page demandé.</summary>
    public Dictionary<string, string> RouteValuesFor(int page)
    {
        var values = new Dictionary<string, string>(RouteValues, StringComparer.OrdinalIgnoreCase)
        {
            [PageParameter] = page.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };
        return values;
    }
}
