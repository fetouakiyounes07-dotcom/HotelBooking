using HotelBooking.Application.Abstractions;
using HotelBooking.Web.Formatting;
using HotelBooking.Web.Models.VoucherCheck;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HotelBooking.Web.Controllers;

/// <summary>
/// Page publique ouverte par le QR code du bon : référence, dates et statut uniquement.
/// Aucune donnée personnelle (nom, téléphone, e-mail, chambre) n'est affichée.
/// </summary>
[AllowAnonymous]
public sealed class VoucherCheckController : Controller
{
    private const int MaxReferenceLength = 32;

    private readonly IReservationRepository _reservations;

    public VoucherCheckController(IReservationRepository reservations)
    {
        _reservations = reservations;
    }

    [HttpGet("bon/{reference}")]
    public async Task<IActionResult> Index(string reference, CancellationToken cancellationToken)
    {
        var clean = (reference ?? string.Empty).Trim();
        if (clean.Length == 0 || clean.Length > MaxReferenceLength)
        {
            return NotFound();
        }

        var reservation = await _reservations.GetByReferenceAsync(clean, cancellationToken);
        if (reservation is null)
        {
            return NotFound();
        }

        return View(new VoucherCheckViewModel(
            reservation.Reference,
            reservation.CheckIn,
            reservation.CheckOut,
            DisplayFormat.Status(reservation.Status)));
    }
}
