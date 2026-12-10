using FluentAssertions;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

/// <summary>
/// États des écrans : le message « aucune… » n'apparaît qu'une fois le chargement terminé, et jamais
/// dans l'écran des tables du restaurant pour un compte qui n'est pas Admin.
/// </summary>
public sealed class ScreenStatesTests : IDisposable
{
    private readonly TestHost _host = new();

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Spa_requests_screen_shows_the_empty_message_after_an_empty_load()
    {
        _host.SignInEmployee();
        var screen = new SpaRequestsViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<SpaRequestsViewModel>());

        await screen.LoadAsync(1);

        screen.IsEmpty.Should().BeTrue();
        screen.ShowEmptyState.Should().BeTrue();
        screen.ShowLoadingState.Should().BeFalse();
    }

    [Fact]
    public async Task Spa_requests_screen_hides_the_empty_message_when_requests_exist()
    {
        _host.SignInEmployee();
        _host.SpaBackOffice.AddPending(1, new DateOnly(2026, 12, 15), new TimeOnly(10, 0));
        var screen = new SpaRequestsViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<SpaRequestsViewModel>());

        await screen.LoadAsync(1);

        screen.ShowEmptyState.Should().BeFalse();
    }

    [Fact]
    public async Task Restaurant_tables_screen_shows_no_empty_message_to_an_employee()
    {
        _host.SignInEmployee();
        var screen = new RestaurantTablesViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<RestaurantTablesViewModel>());

        await screen.LoadAsync();

        screen.ShowAccessDenied.Should().BeTrue();
        screen.ShowEmptyState.Should().BeFalse();
    }

    [Fact]
    public async Task Restaurant_tables_screen_shows_the_empty_message_to_an_administrator_without_tables()
    {
        _host.SignInAdmin();
        var screen = new RestaurantTablesViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<RestaurantTablesViewModel>());

        await screen.LoadAsync();

        screen.ShowEmptyState.Should().BeTrue();
        screen.ShowLoadingState.Should().BeFalse();
    }
}
