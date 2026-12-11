using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Vouchers;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QRCoder;

namespace HotelBooking.Infrastructure.Vouchers;

/// <summary>
/// Génère le bon PDF d'une réservation. Le client ne peut obtenir que ses propres réservations ;
/// le back-office n'est accessible qu'aux Admin actifs. Journaux : références et identifiants uniquement.
/// </summary>
public sealed class ReservationVoucherService : IReservationVoucherService
{
    private const int QrPixelsPerModule = 8;

    /// <summary>Adresse de base utilisée si aucune n'est configurée (développement local).</summary>
    public const string DefaultPublicBaseUrl = "https://localhost:7115";

    private readonly HotelDbContext _db;
    private readonly ILogger<ReservationVoucherService> _logger;
    private readonly string _publicBaseUrl;

    public ReservationVoucherService(HotelDbContext db, ILogger<ReservationVoucherService> logger)
        : this(db, logger, DefaultPublicBaseUrl)
    {
    }

    public ReservationVoucherService(HotelDbContext db, ILogger<ReservationVoucherService> logger, string publicBaseUrl)
    {
        _db = db;
        _logger = logger;
        _publicBaseUrl = publicBaseUrl;
    }

    public Task<ReservationVoucherFile?> CreateForCustomerAsync(
        int customerId, int reservationId, CancellationToken cancellationToken = default)
        => BuildAsync(reservationId, customerId, cancellationToken);

    public async Task<ReservationVoucherFile?> CreateForStaffAsync(
        int staffUserId, int reservationId, CancellationToken cancellationToken = default)
    {
        var isAdministrator = await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);
        if (!isAdministrator)
        {
            _logger.LogWarning("Bon de réservation refusé au compte {UserId} : accès réservé aux administrateurs", staffUserId);
            return null;
        }

        return await BuildAsync(reservationId, null, cancellationToken);
    }

    private async Task<ReservationVoucherFile?> BuildAsync(int reservationId, int? customerId, CancellationToken cancellationToken)
    {
        var row = await _db.Reservations.AsNoTracking()
            .Where(r => r.Id == reservationId && (customerId == null || r.CustomerId == customerId))
            .Select(r => new
            {
                r.Reference,
                r.CheckIn,
                r.CheckOut,
                r.Adults,
                r.Children,
                r.Status,
                r.NightlyPrice,
                r.TotalAmount,
                FirstName = r.Customer.FirstName,
                LastName = r.Customer.LastName,
                RoomNumber = r.Room.Number,
                RoomTypeName = r.Room.RoomType.Name
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (row is null)
        {
            _logger.LogInformation("Bon de réservation indisponible pour la réservation {ReservationId}", reservationId);
            return null;
        }

        var data = new ReservationVoucherData(
            row.Reference,
            $"{row.FirstName} {row.LastName}".Trim(),
            row.RoomNumber,
            row.RoomTypeName,
            row.CheckIn,
            row.CheckOut,
            row.Adults,
            row.Children,
            row.NightlyPrice,
            row.TotalAmount,
            row.Status,
            QrPng(VoucherQrPayload.BuildLink(_publicBaseUrl, row.Reference)));

        var pdf = ReservationVoucherPdf.Render(data);
        _logger.LogInformation("Bon de réservation {Reference} généré", row.Reference);

        return new ReservationVoucherFile($"bon-{row.Reference}.pdf", pdf);
    }

    private static byte[] QrPng(string payload)
    {
        using var generator = new QRCodeGenerator();
        using var qrData = generator.CreateQrCode(payload, QRCodeGenerator.ECCLevel.Q);
        return new PngByteQRCode(qrData).GetGraphic(QrPixelsPerModule);
    }
}
