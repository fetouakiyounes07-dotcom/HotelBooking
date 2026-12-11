using System.Globalization;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Exports;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Infrastructure.Exports;

/// <summary>
/// Export des réservations pour le back-office. Réservé aux Admin actifs, vérifiés en base.
/// Journaux : format, nombre de lignes et identifiant du compte uniquement.
/// </summary>
public sealed class ReservationExportService : IReservationExportService
{
    private readonly HotelDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<ReservationExportService> _logger;

    public ReservationExportService(HotelDbContext db, TimeProvider timeProvider, ILogger<ReservationExportService> logger)
    {
        _db = db;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<ReservationExportFile?> ExportAsync(
        int staffUserId, ReservationExportFormat format, CancellationToken cancellationToken = default)
    {
        var isAdministrator = await _db.Users.AsNoTracking().AnyAsync(
            u => u.Id == staffUserId && u.IsActive && u.Role == UserRole.Admin, cancellationToken);
        if (!isAdministrator)
        {
            _logger.LogWarning("Export des réservations refusé au compte {UserId} : accès réservé aux administrateurs", staffUserId);
            return null;
        }

        var rows = await _db.Reservations.AsNoTracking()
            .OrderByDescending(r => r.CheckIn)
            .ThenByDescending(r => r.Id)
            .Select(r => new ReservationExportRow(
                r.Reference,
                r.Customer.FirstName + " " + r.Customer.LastName,
                r.Room.Number,
                r.CheckIn,
                r.CheckOut,
                r.Status,
                r.TotalAmount))
            .ToListAsync(cancellationToken);

        var stamp = _timeProvider.GetUtcNow().UtcDateTime.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var file = format switch
        {
            ReservationExportFormat.Excel => new ReservationExportFile(
                $"reservations-{stamp}.xlsx",
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                ReservationExcel.Build(rows)),
            ReservationExportFormat.Csv => new ReservationExportFile(
                $"reservations-{stamp}.csv",
                "text/csv",
                ReservationCsv.Build(rows)),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Format d'export inconnu.")
        };

        _logger.LogInformation(
            "Export des réservations ({Format}, {Count} lignes) par le compte {UserId}", format, rows.Count, staffUserId);

        return file;
    }
}
