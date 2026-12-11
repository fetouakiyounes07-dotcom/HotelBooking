using FluentAssertions;
using HotelBooking.Application.Dashboard;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class DashboardViewModelTests : IDisposable
{
    private static readonly DateOnly Today = new(2044, 6, 15);

    private readonly TestHost _host = new();

    public void Dispose() => _host.Dispose();

    private DashboardViewModel CreateViewModel()
        => new(_host.ScopeFactory, _host.Session, new RecordingLogger<DashboardViewModel>());

    /// <summary>20 chambres actives, 12 occupées, 3 bloquées : 5 libres ce soir.</summary>
    private static DashboardSummaryDto Sample(int occupied = 12) => new(
        Today,
        ActiveRooms: 20,
        OccupiedTonight: occupied,
        BlockedTonight: 3,
        ArrivalsToday: 4,
        DeparturesToday: 2,
        NewReservationsToday: 5,
        OpenBalance: 1200m,
        CollectedToday: 350m,
        PendingPaymentCount: 2,
        AlertCount: 4,
        NextDays: Enumerable.Range(0, 7)
            .Select(i => new DayOccupancyDto(Today.AddDays(i), 12 - i, 3, 5 + i))
            .ToList());

    [Fact]
    public async Task An_admin_sees_the_indicators()
    {
        _host.Dashboard.Summary = Sample();
        _host.SignInAdmin();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.DateTitle.Should().Be("Tableau de bord du 15/06/2044");
        vm.OccupancyLabel.Should().Contain("12 / 20 chambres occupées");
        vm.FreeLabel.Should().Contain("5 chambres libres");
        vm.ArrivalsLabel.Should().Be("Arrivées aujourd'hui : 4");
        vm.DeparturesLabel.Should().Be("Départs aujourd'hui : 2");
        vm.NewReservationsLabel.Should().Be("Réservations créées aujourd'hui : 5");
        vm.OpenBalanceLabel.Should().Be("Solde à encaisser : 1200,00 €");
        vm.CollectedTodayLabel.Should().Be("Encaissé aujourd'hui : 350,00 €");
        vm.AlertsLabel.Should().Contain("4").And.Contain("2 paiement(s) en attente");
    }

    [Fact]
    public async Task The_forecast_lists_one_row_per_day()
    {
        _host.Dashboard.Summary = Sample();
        _host.SignInAdmin();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.Days.Should().HaveCount(7);
        vm.Days[0].DateLabel.Should().Contain("15/06");
        vm.Days[0].Occupied.Should().Be("12 occupée(s)");
    }

    [Fact]
    public async Task An_employee_sees_the_access_message_and_no_figures()
    {
        _host.Dashboard.Summary = Sample();
        _host.SignInEmployee();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.AccessMessage.Should().Be(DashboardViewModel.NotAdminMessage);
        vm.OccupancyLabel.Should().BeEmpty();
        vm.Days.Should().BeEmpty();
        _host.Dashboard.Calls.Should().Be(0);
    }

    [Fact]
    public async Task A_technical_failure_shows_the_load_message()
    {
        _host.Dashboard.ThrowOnLoad = new InvalidOperationException("panne simulée");
        _host.SignInAdmin();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.ErrorMessage.Should().Be(DashboardViewModel.LoadErrorMessage);
    }

    [Fact]
    public async Task Refresh_shows_the_new_figures()
    {
        _host.Dashboard.Summary = Sample(occupied: 12);
        _host.SignInAdmin();
        var vm = CreateViewModel();
        await vm.LoadAsync();
        _host.Dashboard.Summary = Sample(occupied: 15);

        await vm.RefreshCommand.ExecuteAsync();

        vm.OccupancyLabel.Should().Contain("15 / 20 chambres occupées");
    }
}
