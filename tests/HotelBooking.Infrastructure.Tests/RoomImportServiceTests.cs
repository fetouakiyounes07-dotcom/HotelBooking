using System.Text;
using ClosedXML.Excel;
using FluentAssertions;
using HotelBooking.Application.Imports;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using HotelBooking.Infrastructure.Imports;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>
/// Import des chambres en base réelle. Chaque test utilise des numéros uniques ; les chambres du seed
/// (101, 102, ...) ne sont jamais modifiées.
/// </summary>
public class RoomImportServiceTests : IClassFixture<SqlServerDatabaseFixture>
{
    private const string Header = "Numéro;Étage;Type de chambre;Actif";

    private readonly SqlServerDatabaseFixture _fixture;

    public RoomImportServiceTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private static string Token() => "R" + Guid.NewGuid().ToString("N")[..8];

    private async Task<int> InsertUserAsync(UserRole role, bool isActive = true)
    {
        await using var db = _fixture.CreateContext();
        var user = new User
        {
            Email = $"import-{Token()}@example.test",
            PasswordHash = "hash-de-test",
            FirstName = "Camille",
            LastName = "Martin",
            Role = role,
            IsActive = isActive,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user.Id;
    }

    private static async Task<string> TypeNameAsync(HotelDbContext db, int roomTypeId)
        => (await db.RoomTypes.AsNoTracking().SingleAsync(t => t.Id == roomTypeId)).Name;

    private static RoomImportService CreateService(HotelDbContext db)
        => new(db, NullLogger<RoomImportService>.Instance);

    private static byte[] Csv(params string[] lines)
        => Encoding.UTF8.GetBytes(string.Join("\r\n", new[] { Header }.Concat(lines)) + "\r\n");

    private static byte[] Excel(params string[][] rows)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Chambres");
        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                sheet.Cell(r + 1, c + 1).Value = rows[r][c];
            }
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    [Fact]
    public async Task Non_administrators_cannot_import_and_nothing_is_created()
    {
        var number = Token();
        var employee = await InsertUserAsync(UserRole.Employee);
        await using var db = _fixture.CreateContext();

        var outcome = await CreateService(db).ImportAsync(
            employee, ImportFileFormat.Csv, Csv($"{number};1;Simple;oui"));

        outcome.Status.Should().Be(RoomImportStatus.NotAuthorized);
        (await db.Rooms.AnyAsync(r => r.Number == number)).Should().BeFalse();
    }

    [Fact]
    public async Task A_valid_csv_creates_every_room_with_its_type_floor_and_status()
    {
        var first = Token();
        var second = Token();
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var simpleName = await TypeNameAsync(db, SeedIds.RoomTypeSimple);

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Csv,
            Csv($"{first};2;{simpleName};oui", $"{second};3;{simpleName};non"));

        outcome.Succeeded.Should().BeTrue();
        outcome.CreatedCount.Should().Be(2);

        var rooms = await db.Rooms.AsNoTracking().Where(r => r.Number == first || r.Number == second).ToListAsync();
        rooms.Should().HaveCount(2);
        rooms.Single(r => r.Number == first).Should().Match<Room>(r => r.Floor == 2 && r.IsActive && r.RoomTypeId == SeedIds.RoomTypeSimple);
        rooms.Single(r => r.Number == second).IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task A_valid_excel_file_creates_the_rooms()
    {
        var number = Token();
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var suiteName = await TypeNameAsync(db, SeedIds.RoomTypeSuite);

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Excel,
            Excel(new[] { "Numéro", "Étage", "Type de chambre" }, new[] { number, "4", suiteName }));

        outcome.Succeeded.Should().BeTrue();
        (await db.Rooms.AsNoTracking().SingleAsync(r => r.Number == number)).Floor.Should().Be(4);
    }

    [Fact]
    public async Task One_invalid_row_rejects_the_whole_file_and_names_the_line()
    {
        var good = Token();
        var bad = Token();
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var simpleName = await TypeNameAsync(db, SeedIds.RoomTypeSimple);

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Csv,
            Csv($"{good};1;{simpleName};oui", $"{bad};abc;{simpleName};oui"));

        outcome.Status.Should().Be(RoomImportStatus.Rejected);
        outcome.Issues.Should().ContainSingle(issue => issue.Line == 3 && issue.Message.Contains("étage"));
        (await db.Rooms.AnyAsync(r => r.Number == good)).Should().BeFalse("tout ou rien : la ligne valide n'est pas créée non plus");
    }

    [Fact]
    public async Task A_number_already_in_the_database_is_refused()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var simpleName = await TypeNameAsync(db, SeedIds.RoomTypeSimple);

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Csv, Csv($"101;1;{simpleName};oui"));

        outcome.Status.Should().Be(RoomImportStatus.Rejected);
        outcome.Issues.Should().ContainSingle(issue => issue.Message.Contains("101") && issue.Message.Contains("existe déjà"));
    }

    [Fact]
    public async Task A_number_repeated_in_the_file_is_refused()
    {
        var number = Token();
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var simpleName = await TypeNameAsync(db, SeedIds.RoomTypeSimple);

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Csv,
            Csv($"{number};1;{simpleName};oui", $"{number.ToLowerInvariant()};1;{simpleName};oui"));

        outcome.Status.Should().Be(RoomImportStatus.Rejected);
        outcome.Issues.Should().ContainSingle(issue => issue.Line == 3 && issue.Message.Contains("répété"));
    }

    [Fact]
    public async Task An_unknown_room_type_is_refused()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Csv, Csv($"{Token()};1;Penthouse inexistant;oui"));

        outcome.Status.Should().Be(RoomImportStatus.Rejected);
        outcome.Issues.Should().ContainSingle(issue => issue.Message.Contains("type de chambre inconnu"));
    }

    [Fact]
    public async Task Formulas_in_text_fields_are_refused_without_being_evaluated()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var simpleName = await TypeNameAsync(db, SeedIds.RoomTypeSimple);

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Csv,
            Csv($"=HYPERLINK(\"http://exemple.test\");1;{simpleName};oui", $"{Token()};1;=1+1;oui"));

        outcome.Status.Should().Be(RoomImportStatus.Rejected);
        outcome.Issues.Should().HaveCount(2);
        outcome.Issues.Should().OnlyContain(issue => issue.Message.Contains("formule"));
    }

    [Fact]
    public async Task An_excel_formula_cell_is_refused()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();

        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Chambres");
        sheet.Cell(1, 1).Value = "Numéro";
        sheet.Cell(1, 2).Value = "Étage";
        sheet.Cell(1, 3).Value = "Type de chambre";
        sheet.Cell(2, 1).FormulaA1 = "\"R\"&\"1\"";
        sheet.Cell(2, 2).Value = 1;
        sheet.Cell(2, 3).Value = "Simple";
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);

        var outcome = await CreateService(db).ImportAsync(admin, ImportFileFormat.Excel, stream.ToArray());

        outcome.Status.Should().Be(RoomImportStatus.Rejected);
        outcome.Issues.Should().Contain(issue => issue.Message.Contains("formule"));
    }

    [Fact]
    public async Task A_missing_column_makes_the_file_unreadable()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Csv, Encoding.UTF8.GetBytes("Numéro;Type de chambre\r\n" + Token() + ";Simple\r\n"));

        outcome.Status.Should().Be(RoomImportStatus.FileUnreadable);
        outcome.FileMessage.Should().Contain("Étage");
    }

    [Fact]
    public async Task An_empty_or_oversized_file_is_unreadable()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();
        var service = CreateService(db);

        var empty = await service.ImportAsync(admin, ImportFileFormat.Csv, Array.Empty<byte>());
        var oversized = await service.ImportAsync(
            admin, ImportFileFormat.Csv, new byte[RoomImportRules.MaxFileBytes + 1]);

        empty.Status.Should().Be(RoomImportStatus.FileUnreadable);
        oversized.Status.Should().Be(RoomImportStatus.FileUnreadable);
    }

    [Fact]
    public async Task A_file_that_is_not_readable_as_csv_is_reported_without_its_content()
    {
        var admin = await InsertUserAsync(UserRole.Admin);
        await using var db = _fixture.CreateContext();

        var outcome = await CreateService(db).ImportAsync(
            admin, ImportFileFormat.Csv, new byte[] { 0x4E, 0xFF, 0x3B, 0xFE });

        outcome.Status.Should().Be(RoomImportStatus.FileUnreadable);
        outcome.FileMessage.Should().NotContain("�");
    }
}
