using System.IO;
using System.Text;
using FluentAssertions;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class ReservationsViewModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly RecordingLogger<ReservationsViewModel> _logger = new();
    private readonly ReservationsViewModel _viewModel;
    private readonly string _target = Path.Combine(Path.GetTempPath(), $"bon-test-{Guid.NewGuid():N}.pdf");
    private readonly string _exportTarget = Path.Combine(Path.GetTempPath(), $"export-test-{Guid.NewGuid():N}");

    public ReservationsViewModelTests()
    {
        _host.SignInAdmin();
        _viewModel = new ReservationsViewModel(_host.ScopeFactory, _host.Session, _host.FileDialog, _host.SaveDialog, _logger);
    }

    public void Dispose()
    {
        _host.Dispose();
        if (File.Exists(_target))
        {
            File.Delete(_target);
        }

        foreach (var path in new[] { _exportTarget + ".csv", _exportTarget + ".xlsx" })
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public async Task Load_lists_reservations_most_recent_arrival_first_with_the_count()
    {
        _host.Reservations.Add("HB-2041-0001", checkIn: new DateOnly(2041, 3, 1));
        _host.Reservations.Add("HB-2041-0002", checkIn: new DateOnly(2041, 4, 1));

        await _viewModel.LoadAsync(1);

        _viewModel.Reservations.Select(r => r.Reference).Should().Equal("HB-2041-0002", "HB-2041-0001");
        _viewModel.Reservations[0].CheckIn.Should().Be("01/04/2041");
        _viewModel.CountLabel.Should().Be("2 réservations");
        _viewModel.ShowEmptyState.Should().BeFalse();
    }

    [Fact]
    public async Task Pagination_moves_between_pages_within_bounds()
    {
        for (var i = 1; i <= 25; i++)
        {
            _host.Reservations.Add($"HB-2041-{i:0000}", checkIn: new DateOnly(2041, 1, 1).AddDays(i));
        }

        await _viewModel.LoadAsync(1);

        _viewModel.Reservations.Should().HaveCount(ReservationsViewModel.PageSize);
        _viewModel.TotalPages.Should().Be(2);
        _viewModel.PreviousPageCommand.CanExecute(null).Should().BeFalse();

        await _viewModel.NextPageCommand.ExecuteAsync();

        _viewModel.Page.Should().Be(2);
        _viewModel.Reservations.Should().HaveCount(5);
        _viewModel.PageLabel.Should().Be("Page 2 sur 2");
    }

    [Fact]
    public async Task Download_writes_the_pdf_to_the_chosen_path()
    {
        _host.Reservations.Add("HB-2041-0001");
        await _viewModel.LoadAsync(1);
        _viewModel.SelectedReservation = _viewModel.Reservations[0];
        _host.FileDialog.PathToReturn = _target;

        await _viewModel.DownloadVoucherCommand.ExecuteAsync();

        File.Exists(_target).Should().BeTrue();
        Encoding.ASCII.GetString(File.ReadAllBytes(_target)).Should().StartWith("%PDF");
        _host.FileDialog.SuggestedNames.Should().Equal("bon-test-1.pdf");
        _viewModel.StatusMessage.Should().Contain("HB-2041-0001").And.Contain("enregistré");
        _viewModel.ErrorMessage.Should().BeNull();
        _host.Vouchers.StaffRequests.Should().Equal((1, 1));
    }

    [Fact]
    public async Task Cancelling_the_save_dialog_writes_nothing_and_shows_no_error()
    {
        _host.Reservations.Add("HB-2041-0001");
        await _viewModel.LoadAsync(1);
        _viewModel.SelectedReservation = _viewModel.Reservations[0];
        _host.FileDialog.PathToReturn = null;

        await _viewModel.DownloadVoucherCommand.ExecuteAsync();

        File.Exists(_target).Should().BeFalse();
        _viewModel.ErrorMessage.Should().BeNull();
        _viewModel.StatusMessage.Should().BeNull();
    }

    [Fact]
    public async Task Download_needs_a_selected_reservation()
    {
        _host.Reservations.Add("HB-2041-0001");
        await _viewModel.LoadAsync(1);

        _viewModel.DownloadVoucherCommand.CanExecute(null).Should().BeFalse();

        _viewModel.SelectedReservation = _viewModel.Reservations[0];

        _viewModel.DownloadVoucherCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Unknown_reservation_shows_a_message_and_writes_nothing()
    {
        _host.Reservations.Add("HB-2041-0001");
        _host.Vouchers.Available = false;
        await _viewModel.LoadAsync(1);
        _viewModel.SelectedReservation = _viewModel.Reservations[0];
        _host.FileDialog.PathToReturn = _target;

        await _viewModel.DownloadVoucherCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(ReservationsViewModel.VoucherNotFoundMessage);
        File.Exists(_target).Should().BeFalse();
    }

    [Fact]
    public async Task Voucher_failure_shows_a_message_and_keeps_personal_details_out_of_the_logs()
    {
        _host.Reservations.Add("HB-2041-0001", customerName: "Alice Durand");
        await _viewModel.LoadAsync(1);
        _viewModel.SelectedReservation = _viewModel.Reservations[0];
        _host.FileDialog.PathToReturn = _target;
        _host.Vouchers.ThrowOnCreate = new InvalidOperationException("erreur simulée");

        await _viewModel.DownloadVoucherCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(ReservationsViewModel.VoucherErrorMessage);
        _logger.Entries.Should().NotBeEmpty();
        _logger.AllText.Should().NotContain("Alice").And.NotContain("Durand").And.NotContain("HB-2041-0001");
    }

    [Fact]
    public async Task Employee_is_refused_without_any_call()
    {
        _host.Reservations.Add("HB-2041-0001");
        _host.Session.SignOut();
        _host.SignInEmployee();
        var screen = new ReservationsViewModel(_host.ScopeFactory, _host.Session, _host.FileDialog, _host.SaveDialog, _logger);

        await screen.LoadAsync(1);

        screen.ShowAccessDenied.Should().BeTrue();
        screen.AccessMessage.Should().Be(ReservationsViewModel.NotAdminMessage);
        screen.Reservations.Should().BeEmpty();
        screen.RefreshCommand.CanExecute(null).Should().BeFalse();
        _host.Vouchers.StaffRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task Load_failure_shows_the_message()
    {
        _host.Reservations.ThrowOnLoad = new InvalidOperationException("base injoignable (simulé)");

        await _viewModel.LoadAsync(1);

        _viewModel.ErrorMessage.Should().Be(ReservationsViewModel.LoadErrorMessage);
        _viewModel.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task Csv_export_is_written_to_the_chosen_path()
    {
        _host.SaveDialog.PathToReturn = _exportTarget + ".csv";

        await _viewModel.ExportCsvCommand.ExecuteAsync();

        File.Exists(_exportTarget + ".csv").Should().BeTrue();
        _host.SaveDialog.Extensions.Should().Equal(".csv");
        _host.Exports.Requests.Should().Equal((1, HotelBooking.Application.Exports.ReservationExportFormat.Csv));
        _viewModel.StatusMessage.Should().Contain("reservations-test.csv");
        _viewModel.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task Excel_export_uses_the_xlsx_extension()
    {
        _host.SaveDialog.PathToReturn = _exportTarget + ".xlsx";

        await _viewModel.ExportExcelCommand.ExecuteAsync();

        File.Exists(_exportTarget + ".xlsx").Should().BeTrue();
        _host.SaveDialog.Extensions.Should().Equal(".xlsx");
        _host.Exports.Requests.Should().Equal((1, HotelBooking.Application.Exports.ReservationExportFormat.Excel));
    }

    [Fact]
    public async Task Cancelled_export_writes_nothing_and_shows_no_error()
    {
        _host.SaveDialog.PathToReturn = null;

        await _viewModel.ExportCsvCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().BeNull();
        _viewModel.StatusMessage.Should().BeNull();
        _host.Exports.Requests.Should().HaveCount(1);
    }

    [Fact]
    public async Task Unavailable_export_shows_the_access_message()
    {
        _host.Exports.Available = false;

        await _viewModel.ExportCsvCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(ReservationsViewModel.ExportUnavailableMessage);
        _host.SaveDialog.Extensions.Should().BeEmpty();
    }

    [Fact]
    public async Task Export_failure_shows_a_message_and_keeps_personal_details_out_of_the_logs()
    {
        _host.Reservations.Add("HB-2041-0001", customerName: "Alice Durand");
        await _viewModel.LoadAsync(1);
        _host.SaveDialog.PathToReturn = _exportTarget + ".csv";
        _host.Exports.ThrowOnExport = new InvalidOperationException("erreur simulée");

        await _viewModel.ExportCsvCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(ReservationsViewModel.ExportErrorMessage);
        _logger.AllText.Should().NotContain("Alice").And.NotContain("Durand");
    }

    [Fact]
    public void Employee_cannot_run_an_export()
    {
        _host.Session.SignOut();
        _host.SignInEmployee();
        var screen = new ReservationsViewModel(_host.ScopeFactory, _host.Session, _host.FileDialog, _host.SaveDialog, _logger);

        screen.ExportCsvCommand.CanExecute(null).Should().BeFalse();
        screen.ExportExcelCommand.CanExecute(null).Should().BeFalse();
    }
}
