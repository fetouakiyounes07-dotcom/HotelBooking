using FluentAssertions;
using HotelBooking.Application.Restaurant;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class RestaurantTablesViewModelTests : IDisposable
{
    private static readonly DateOnly Day = new(2026, 12, 15);

    private readonly TestHost _host = new();
    private readonly RecordingLogger<RestaurantTablesViewModel> _logger = new();
    private readonly RestaurantTablesViewModel _viewModel;

    public RestaurantTablesViewModelTests()
    {
        _host.SignInAdmin();
        _viewModel = new RestaurantTablesViewModel(_host.ScopeFactory, _host.Session, _logger);
    }

    public void Dispose() => _host.Dispose();

    private FakeRestaurantTables Store => _host.RestaurantTables;

    private async Task SelectAsync(int id)
    {
        _viewModel.SelectedTable = _viewModel.Tables.Single(t => t.Id == id);
        await _viewModel.BookingsLoading;
    }

    [Fact]
    public async Task Load_lists_tables_by_name_with_their_upcoming_booking_counts()
    {
        Store.AddTable("T2", 2);
        var t1 = Store.AddTable("T1", 4);
        Store.AddUpcomingBooking(t1, "RB-2026-0001", 2, Day, new TimeOnly(19, 0));

        await _viewModel.LoadAsync();

        _viewModel.Tables.Select(t => t.Name).Should().Equal("T1", "T2");
        _viewModel.Tables[0].UpcomingBookingCount.Should().Be(1);
        _viewModel.CountLabel.Should().Be("2 tables");
        _viewModel.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public async Task Selecting_a_table_fills_the_form_and_loads_its_upcoming_bookings()
    {
        var id = Store.AddTable("T3", 4);
        Store.AddUpcomingBooking(id, "RB-2026-0002", 3, Day, new TimeOnly(20, 0));
        await _viewModel.LoadAsync();

        await SelectAsync(id);

        _viewModel.TableName.Should().Be("T3");
        _viewModel.CapacityText.Should().Be("4");
        _viewModel.FormTitle.Should().Be("Table T3");
        _viewModel.ToggleActiveLabel.Should().Be("Désactiver");
        _viewModel.UpcomingBookings.Should().ContainSingle().Which.Reference.Should().Be("RB-2026-0002");
        _viewModel.UpcomingBookingsLabel.Should().Be("1 réservation à venir");
    }

    [Fact]
    public async Task Creating_a_table_adds_it_to_the_list_and_selects_it()
    {
        await _viewModel.LoadAsync();
        _viewModel.NewCommand.Execute(null);
        _viewModel.TableName = "  T7  ";
        _viewModel.CapacityText = "6";

        await _viewModel.SaveCommand.ExecuteAsync();

        _viewModel.StatusMessage.Should().Be("Table T7 créée.");
        _viewModel.ErrorMessage.Should().BeNull();
        _viewModel.Tables.Should().ContainSingle(t => t.Name == "T7" && t.Capacity == 6 && t.IsActive);
        _viewModel.SelectedTable?.Name.Should().Be("T7");
    }

    [Fact]
    public void Save_stays_disabled_and_explains_an_invalid_capacity()
    {
        _viewModel.TableName = "T9";
        _viewModel.CapacityText = "13";

        _viewModel.IsCapacityValid.Should().BeFalse();
        _viewModel.CapacityError.Should().Be(RestaurantTablesViewModel.CapacityRuleMessage);
        _viewModel.SaveCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Deleting_a_table_that_has_received_bookings_is_refused_and_it_stays_listed()
    {
        var id = Store.AddTable("T4", 4);
        Store.AddUpcomingBooking(id, "RB-2026-0003", 2, Day, new TimeOnly(19, 0));
        await _viewModel.LoadAsync();
        await SelectAsync(id);

        await _viewModel.DeleteCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(RestaurantTablesViewModel.HasBookingsMessage);
        _viewModel.Tables.Should().ContainSingle(t => t.Id == id);
    }

    [Fact]
    public async Task Cancelling_the_delete_confirmation_keeps_the_table()
    {
        var id = Store.AddTable("T6", 8);
        await _viewModel.LoadAsync();
        await SelectAsync(id);
        _viewModel.ConfirmDelete = _ => false;

        await _viewModel.DeleteCommand.ExecuteAsync();

        _viewModel.Tables.Should().ContainSingle(t => t.Id == id);
        _viewModel.StatusMessage.Should().BeNull();
    }

    [Fact]
    public async Task Deactivating_a_table_without_upcoming_bookings_marks_it_unavailable()
    {
        var id = Store.AddTable("T5", 6);
        await _viewModel.LoadAsync();
        await SelectAsync(id);

        await _viewModel.ToggleActiveCommand.ExecuteAsync();

        _viewModel.StatusMessage.Should().Be("Table T5 désactivée.");
        _viewModel.Tables.Should().ContainSingle(t => t.Id == id && !t.IsActive);
        _viewModel.ToggleActiveLabel.Should().Be("Réactiver");
    }

    [Fact]
    public async Task Employee_sees_the_access_message_and_cannot_read_or_change_any_table()
    {
        Store.AddTable("T8", 4);
        _host.Session.SignOut();
        _host.SignInEmployee();
        var screen = new RestaurantTablesViewModel(_host.ScopeFactory, _host.Session, _logger);

        await screen.LoadAsync();

        screen.ShowAccessDenied.Should().BeTrue();
        screen.AccessMessage.Should().Be(RestaurantTablesViewModel.NotAdminMessage);
        screen.Tables.Should().BeEmpty();
        screen.NewCommand.CanExecute(null).Should().BeFalse();
        screen.RefreshCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Load_failure_shows_the_message_and_keeps_the_screen_usable()
    {
        Store.ThrowOnLoad = new InvalidOperationException("base injoignable (simulé)");

        await _viewModel.LoadAsync();

        _viewModel.ErrorMessage.Should().Be(RestaurantTablesViewModel.LoadErrorMessage);
        _viewModel.IsBusy.Should().BeFalse();
        _viewModel.NewCommand.CanExecute(null).Should().BeTrue();
    }
}
