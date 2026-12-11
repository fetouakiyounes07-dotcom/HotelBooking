using System.Text;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Reservations;
using HotelBooking.Application.Vouchers;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.Dialogs;

namespace HotelBooking.Wpf.Tests;

/// <summary>Réservations du back-office en mémoire, triées comme en base (arrivée la plus récente d'abord).</summary>
public sealed class FakeReservationBackOffice : IReservationBackOffice
{
    private readonly List<ReservationListItemDto> _items = new();

    public Exception? ThrowOnLoad { get; set; }

    public ReservationListItemDto Add(
        string reference,
        string customerName = "Alice Durand",
        string room = "101",
        DateOnly? checkIn = null,
        decimal total = 300m)
    {
        var arrival = checkIn ?? new DateOnly(2041, 3, 1);
        var item = new ReservationListItemDto(
            _items.Count + 1, reference, customerName, room, arrival, arrival.AddDays(2), ReservationStatus.Confirmed, total);
        _items.Add(item);
        return item;
    }

    public Task<PagedResult<ReservationListItemDto>> SearchAsync(
        int staffUserId, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        var sorted = _items.OrderByDescending(r => r.CheckIn).ThenByDescending(r => r.Id).ToList();
        var items = sorted.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedResult<ReservationListItemDto>(items, page, pageSize, sorted.Count));
    }
}

/// <summary>Bons en mémoire : un faux PDF, un refus (réservation introuvable) ou une erreur simulée.</summary>
public sealed class FakeReservationVouchers : IReservationVoucherService
{
    public static readonly byte[] FakePdf = Encoding.ASCII.GetBytes("%PDF-1.4 bon de test");

    public List<(int StaffUserId, int ReservationId)> StaffRequests { get; } = new();

    public bool Available { get; set; } = true;
    public Exception? ThrowOnCreate { get; set; }

    public Task<ReservationVoucherFile?> CreateForCustomerAsync(
        int customerId, int reservationId, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Le back-office n'appelle pas le bon client.");

    public Task<ReservationVoucherFile?> CreateForStaffAsync(
        int staffUserId, int reservationId, CancellationToken cancellationToken = default)
    {
        StaffRequests.Add((staffUserId, reservationId));
        if (ThrowOnCreate is not null)
        {
            throw ThrowOnCreate;
        }

        ReservationVoucherFile? file = Available
            ? new ReservationVoucherFile($"bon-test-{reservationId}.pdf", FakePdf)
            : null;
        return Task.FromResult(file);
    }
}

/// <summary>Boîte d'enregistrement simulée : chemin imposé, ou null pour une annulation.</summary>
public sealed class FakeVoucherFileDialog : IVoucherFileDialog
{
    public string? PathToReturn { get; set; }
    public List<string> SuggestedNames { get; } = new();

    public string? ChooseSavePath(string suggestedFileName)
    {
        SuggestedNames.Add(suggestedFileName);
        return PathToReturn;
    }
}

/// <summary>Exports en mémoire : un faux fichier, un refus (accès) ou une erreur simulée.</summary>
public sealed class FakeReservationExports : HotelBooking.Application.Abstractions.IReservationExportService
{
    public List<(int StaffUserId, HotelBooking.Application.Exports.ReservationExportFormat Format)> Requests { get; } = new();

    public bool Available { get; set; } = true;
    public Exception? ThrowOnExport { get; set; }

    public Task<HotelBooking.Application.Exports.ReservationExportFile?> ExportAsync(
        int staffUserId,
        HotelBooking.Application.Exports.ReservationExportFormat format,
        CancellationToken cancellationToken = default)
    {
        Requests.Add((staffUserId, format));
        if (ThrowOnExport is not null)
        {
            throw ThrowOnExport;
        }

        if (!Available)
        {
            return Task.FromResult<HotelBooking.Application.Exports.ReservationExportFile?>(null);
        }

        var isExcel = format == HotelBooking.Application.Exports.ReservationExportFormat.Excel;
        var file = new HotelBooking.Application.Exports.ReservationExportFile(
            isExcel ? "reservations-test.xlsx" : "reservations-test.csv",
            isExcel ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" : "text/csv",
            Encoding.ASCII.GetBytes("Reference;Client\r\n"));
        return Task.FromResult<HotelBooking.Application.Exports.ReservationExportFile?>(file);
    }
}

/// <summary>Boîte d'enregistrement des exports simulée : chemin imposé, ou null pour une annulation.</summary>
public sealed class FakeFileSaveDialog : HotelBooking.Wpf.Dialogs.IFileSaveDialog
{
    public string? PathToReturn { get; set; }
    public List<string> Extensions { get; } = new();

    public string? ChooseSavePath(string suggestedFileName, string filter, string extension)
    {
        Extensions.Add(extension);
        return PathToReturn;
    }
}
