using HotelBooking.Application.Abstractions;
using HotelBooking.Web.Models.Spa;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>Catalogue public du spa (consultation seule, pas de réservation à ce stade).</summary>
[AllowAnonymous]
public sealed class SpaController : Controller
{
    private readonly ISpaCatalog _catalog;

    public SpaController(ISpaCatalog catalog)
    {
        _catalog = catalog;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
        => View(await _catalog.GetCategoriesAsync(cancellationToken));

    /// <summary>GET /Spa/Category/{id} : prestations actives d'une catégorie, et liens vers les autres.</summary>
    [HttpGet]
    public async Task<IActionResult> Category(int id, CancellationToken cancellationToken)
    {
        var categories = await _catalog.GetCategoriesAsync(cancellationToken);
        var category = categories.FirstOrDefault(c => c.Id == id);
        if (category is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("NotFound");
        }

        return View(new SpaCategoryViewModel(category, categories.Where(c => c.Id != id).ToList()));
    }
}
