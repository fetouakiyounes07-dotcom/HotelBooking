using System.IO;
using System.Text;
using FluentAssertions;
using HotelBooking.Application.Imports;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class ImportViewModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly List<string> _files = new();

    public void Dispose()
    {
        _host.Dispose();
        foreach (var file in _files.Where(File.Exists))
        {
            File.Delete(file);
        }
    }

    private string TempFile(string extension, byte[]? content = null)
    {
        var path = Path.Combine(Path.GetTempPath(), $"import-test-{Guid.NewGuid():N}{extension}");
        File.WriteAllBytes(path, content ?? Encoding.UTF8.GetBytes("Numéro;Étage;Type de chambre\r\n"));
        _files.Add(path);
        return path;
    }

    private ImportViewModel CreateViewModel()
        => new(_host.ScopeFactory, _host.Session, _host.FileOpenDialog, new RecordingLogger<ImportViewModel>());

    [Theory]
    [InlineData(".CSV", ImportFileFormat.Csv)]
    [InlineData(".xlsx", ImportFileFormat.Excel)]
    [InlineData(".txt", null)]
    [InlineData(".pdf", null)]
    public void The_format_comes_from_the_extension(string extension, ImportFileFormat? expected)
    {
        ImportViewModel.FormatFor("chambres" + extension).Should().Be(expected);
    }

    [Fact]
    public async Task An_admin_imports_the_chosen_csv_and_sees_the_count()
    {
        _host.SignInAdmin();
        var path = TempFile(".csv");
        _host.FileOpenDialog.PathToReturn = path;
        _host.RoomImports.Outcome = RoomImportOutcome.Imported(2);
        var vm = CreateViewModel();

        await vm.ImportCommand.ExecuteAsync();

        vm.StatusMessage.Should().Be($"2 chambre(s) importée(s) depuis {Path.GetFileName(path)}.");
        vm.ErrorMessage.Should().BeNull();
        _host.RoomImports.Calls.Should().ContainSingle(call => call.Format == ImportFileFormat.Csv && call.StaffUserId == 1);
    }

    [Fact]
    public async Task An_excel_file_is_sent_with_the_excel_format()
    {
        _host.SignInAdmin();
        _host.FileOpenDialog.PathToReturn = TempFile(".xlsx");
        var vm = CreateViewModel();

        await vm.ImportCommand.ExecuteAsync();

        _host.RoomImports.Calls.Should().ContainSingle(call => call.Format == ImportFileFormat.Excel);
    }

    [Fact]
    public async Task An_employee_cannot_import_and_nothing_is_read()
    {
        _host.SignInEmployee();
        _host.FileOpenDialog.PathToReturn = TempFile(".csv");
        var vm = CreateViewModel();

        vm.AccessMessage.Should().Be(ImportViewModel.NotAdminMessage);
        vm.ImportCommand.CanExecute(null).Should().BeFalse();
        await vm.ImportCommand.ExecuteAsync();

        _host.FileOpenDialog.Calls.Should().Be(0);
        _host.RoomImports.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task A_cancelled_dialog_changes_nothing()
    {
        _host.SignInAdmin();
        _host.FileOpenDialog.PathToReturn = null;
        var vm = CreateViewModel();

        await vm.ImportCommand.ExecuteAsync();

        vm.StatusMessage.Should().BeNull();
        vm.ErrorMessage.Should().BeNull();
        _host.RoomImports.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task An_unsupported_extension_is_refused_before_anything_is_read()
    {
        _host.SignInAdmin();
        _host.FileOpenDialog.PathToReturn = TempFile(".pdf");
        var vm = CreateViewModel();

        await vm.ImportCommand.ExecuteAsync();

        vm.ErrorMessage.Should().Be(ImportViewModel.UnsupportedFileMessage);
        _host.RoomImports.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task An_oversized_file_is_refused_before_it_is_sent()
    {
        _host.SignInAdmin();
        _host.FileOpenDialog.PathToReturn = TempFile(".csv", new byte[RoomImportRules.MaxFileBytes + 1]);
        var vm = CreateViewModel();

        await vm.ImportCommand.ExecuteAsync();

        vm.ErrorMessage.Should().Be(ImportViewModel.TooLargeMessage);
        _host.RoomImports.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task A_rejected_import_lists_each_line_and_creates_nothing()
    {
        _host.SignInAdmin();
        _host.FileOpenDialog.PathToReturn = TempFile(".csv");
        _host.RoomImports.Outcome = RoomImportOutcome.Rejected(new[]
        {
            new RoomImportIssue(5, "numéro répété"),
            new RoomImportIssue(3, "étage invalide")
        });
        var vm = CreateViewModel();

        await vm.ImportCommand.ExecuteAsync();

        vm.ErrorMessage.Should().Be(ImportViewModel.RejectedMessage);
        vm.StatusMessage.Should().BeNull();
        vm.IssuesText.Should().Contain("Ligne 5 : numéro répété").And.Contain("Ligne 3 : étage invalide");
    }

    [Fact]
    public async Task An_unreadable_file_shows_the_reason_from_the_service()
    {
        _host.SignInAdmin();
        _host.FileOpenDialog.PathToReturn = TempFile(".csv");
        _host.RoomImports.Outcome = RoomImportOutcome.Unreadable("Colonnes manquantes : Étage.");
        var vm = CreateViewModel();

        await vm.ImportCommand.ExecuteAsync();

        vm.ErrorMessage.Should().Be("Colonnes manquantes : Étage.");
    }

    [Fact]
    public async Task A_technical_failure_shows_a_generic_message_and_releases_the_button()
    {
        _host.SignInAdmin();
        _host.FileOpenDialog.PathToReturn = TempFile(".csv");
        _host.RoomImports.ThrowOnImport = new InvalidOperationException("panne simulée");
        var vm = CreateViewModel();

        await vm.ImportCommand.ExecuteAsync();

        vm.ErrorMessage.Should().Be(ImportViewModel.TechnicalErrorMessage);
        vm.IsBusy.Should().BeFalse();
        vm.ImportCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public void The_list_of_issues_is_capped_and_says_how_many_are_left()
    {
        var issues = Enumerable.Range(1, ImportViewModel.MaxIssuesShown + 5)
            .Select(line => new RoomImportIssue(line + 1, "erreur"))
            .ToList();

        var text = ImportViewModel.DescribeIssues(issues);

        var lines = text.Split(Environment.NewLine);
        lines.Should().HaveCount(ImportViewModel.MaxIssuesShown + 1);
        lines[0].Should().Be("Ligne 2 : erreur");
        lines[^1].Should().Be("… et 5 autre(s) erreur(s).");
    }

    [Fact]
    public void An_issue_on_the_whole_file_has_no_line_prefix()
    {
        var text = ImportViewModel.DescribeIssues(new[]
        {
            new RoomImportIssue(0, "un numéro vient d'être créé ; relancez l'import")
        });

        text.Should().Be("un numéro vient d'être créé ; relancez l'import");
    }
}
