using System.Text;
using ClosedXML.Excel;
using FluentAssertions;
using HotelBooking.Application.Exports;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Infrastructure.Exports;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Exports des réservations (CSV et Excel). Chaque test utilise des références de l'année 2042,
/// réservée à cette classe, et un nom de client unique.
/// </summary>
public class ReservationExportTests : IClassFixture<SqlServerDatabaseFixture>
{
    private static readonly FixedTimeProvider Clock = new(2042, 5, 1);
    private static int _nextSequence = 1;

    private readonly SqlServerDatabaseFixture _fixture;

    public ReservationExportTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string NextReference() => $"HB-2042-{Interlocked.Increment(ref _nextSequence):0000}";

    private async Task<string> InsertReservationAsync(string firstName, string lastName)
    {
        await using var db = _fixture.CreateContext();
        var customer = new Customer
        {
            FirstName = firstName,
            LastName = lastName,
            Email = $"export-{Guid.NewGuid():N}@example.test",
            Phone = "0600000000",
            CreatedAtUtc = DateTime.UtcNow
        };
        var reference = NextReference();
        db.Customers.Add(customer);
        db.Reservations.Add(new Reservation
        {
            Reference = reference,
            Customer = customer,
            RoomId = SeedIds.Room101,
            CheckIn = new DateOnly(2042, 5, 1),
            CheckOut = new DateOnly(2042, 5, 3),
            Adults = 2,
            Children = 0,
            Status = ReservationStatus.Confirmed,
            NightlyPrice = 110m,
            TotalAmount = 220m,
            CreatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return reference;
    }

    private async Task<int> CreateStaffAsync(UserRole role)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"export-staff-{Guid.NewGuid():N}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = "Martin",
            Role = role,
            IsActive = true,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    [Fact]
    public async Task Csv_export_escapes_fields_and_starts_with_a_byte_order_mark()
    {
        var reference = await InsertReservationAsync("Léa; \"la\" voyageuse", "Test");
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = new ReservationExportService(db, Clock, NullLogger<ReservationExportService>.Instance);

        var file = await service.ExportAsync(admin, ReservationExportFormat.Csv);

        file.Should().NotBeNull();
        file!.FileName.Should().Be("reservations-2042-05-01.csv");
        file.ContentType.Should().Be("text/csv");

        var text = Encoding.UTF8.GetString(file.Content);
        text.Should().StartWith("﻿");
        text.Should().Contain("Référence;Client;Chambre;Arrivée;Départ;Nuits;Statut;Montant total\r\n");
        text.Should().Contain($"{reference};\"Léa; \"\"la\"\" voyageuse Test\";101;01/05/2042;03/05/2042;2;Confirmée;220,00\r\n");
    }

    [Fact]
    public async Task Csv_export_neutralizes_spreadsheet_formulas()
    {
        var reference = await InsertReservationAsync("=HYPERLINK(\"http://example.test\")", "Piège");
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = new ReservationExportService(db, Clock, NullLogger<ReservationExportService>.Instance);

        var file = await service.ExportAsync(admin, ReservationExportFormat.Csv);

        var text = Encoding.UTF8.GetString(file!.Content);
        text.Should().Contain($"{reference};\"'=HYPERLINK");
        text.Should().NotContain($"{reference};=HYPERLINK");
    }

    [Fact]
    public async Task Excel_export_holds_the_reservation_with_dates_and_amounts()
    {
        var reference = await InsertReservationAsync("Yasmine", "Excel");
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = new ReservationExportService(db, Clock, NullLogger<ReservationExportService>.Instance);

        var file = await service.ExportAsync(admin, ReservationExportFormat.Excel);

        file.Should().NotBeNull();
        file!.FileName.Should().Be("reservations-2042-05-01.xlsx");
        // Un .xlsx est une archive ZIP : elle commence par « PK ».
        Encoding.ASCII.GetString(file.Content, 0, 2).Should().Be("PK");

        using var stream = new MemoryStream(file.Content);
        using var workbook = new XLWorkbook(stream);
        var sheet = workbook.Worksheet(1);
        sheet.Cell(1, 1).GetString().Should().Be("Référence");
        sheet.Cell(1, 8).GetString().Should().Be("Montant total (€)");

        var line = sheet.RowsUsed().Single(r => r.Cell(1).GetString() == reference);
        line.Cell(2).GetString().Should().Be("Yasmine Excel");
        line.Cell(6).GetDouble().Should().Be(2);
        line.Cell(7).GetString().Should().Be("Confirmée");
        line.Cell(8).GetDouble().Should().Be(220);
    }

    [Fact]
    public async Task Only_an_active_administrator_can_export()
    {
        await InsertReservationAsync("Refusé", "Export");
        var employee = await CreateStaffAsync(UserRole.Employee);
        var admin = await CreateStaffAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = new ReservationExportService(db, Clock, NullLogger<ReservationExportService>.Instance);

        (await service.ExportAsync(employee, ReservationExportFormat.Csv)).Should().BeNull();
        (await service.ExportAsync(employee, ReservationExportFormat.Excel)).Should().BeNull();
        (await service.ExportAsync(admin, ReservationExportFormat.Csv)).Should().NotBeNull();
    }
}
