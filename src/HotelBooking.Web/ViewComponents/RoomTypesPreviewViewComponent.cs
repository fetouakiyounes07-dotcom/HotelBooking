using HotelBooking.Application.Abstractions;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.ViewComponents;

/// <summary>
/// Aperçu des types de chambre réels (nom, capacité, tarif courant) pour la page d'accueil.
/// Composant de vue plutôt que modèle de HomeController : la page d'accueil garde son contrôleur inchangé.
/// </summary>
public sealed class RoomTypesPreviewViewComponent : ViewComponent
{
    private readonly IRoomCatalog _catalog;

    public RoomTypesPreviewViewComponent(IRoomCatalog catalog)
    {
        _catalog = catalog;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var roomTypes = await _catalog.GetRoomTypesAsync(HttpContext.RequestAborted);
        return View(roomTypes);
    }
}
