using FluentAssertions;
using HotelBooking.Application.Rooms;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class RoomAvailabilityViewModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly RecordingLogger<RoomAvailabilityViewModel> _logger = new();
    private readonly RoomAvailabilityViewModel _viewModel;

    public RoomAvailabilityViewModelTests()
    {
        _host.SignInAdmin();
        _viewModel = new RoomAvailabilityViewModel(_host.ScopeFactory, _host.Session, _logger);
    }

    public void Dispose() => _host.Dispose();

    private FakeRoomAvailability Store => _host.RoomAvailability;

    /// <summary>Charge la liste, sélectionne la chambre et attend ses blocages.</summary>
    private async Task SelectAsync(int roomId)
    {
        await _viewModel.LoadAsync(roomId);
        await _viewModel.BlocksLoading;
    }

    private void FillValidBlock(string reason = "Peinture")
    {
        _viewModel.BlockStart = new DateTime(2044, 5, 1);
        _viewModel.BlockEnd = new DateTime(2044, 5, 4);
        _viewModel.BlockReason = reason;
    }

    [Fact]
    public async Task Load_lists_rooms_by_number_with_their_upcoming_counts()
    {
        Store.AddRoom("102", upcomingReservations: 2);
        Store.AddRoom("101");

        await _viewModel.LoadAsync();

        _viewModel.Rooms.Select(r => r.Number).Should().Equal("101", "102");
        _viewModel.Rooms[1].UpcomingReservationCount.Should().Be(2);
        _viewModel.CountLabel.Should().Be("2 chambres");
    }

    [Fact]
    public async Task Selecting_a_room_loads_its_upcoming_blocks()
    {
        var room = Store.AddRoom("101");
        Store.AddBlock(room.Id, new DateOnly(2044, 5, 1), new DateOnly(2044, 5, 4), "Peinture");

        await SelectAsync(room.Id);

        _viewModel.Blocks.Should().ContainSingle(b => b.Reason == "Peinture");
        _viewModel.FormTitle.Should().Be("Chambre 101");
        _viewModel.BlockListLabel.Should().Be("1 blocage à venir");
    }

    [Fact]
    public async Task Adding_a_block_lists_it_and_clears_the_form()
    {
        var room = Store.AddRoom("101");
        await SelectAsync(room.Id);
        FillValidBlock("  Peinture  ");

        await _viewModel.AddBlockCommand.ExecuteAsync();
        await _viewModel.BlocksLoading;

        _viewModel.StatusMessage.Should().Be("Blocage ajouté sur la chambre 101.");
        _viewModel.ErrorMessage.Should().BeNull();
        _viewModel.Blocks.Should().ContainSingle(b => b.Reason == "Peinture");
        _viewModel.BlockReason.Should().BeEmpty();
        _viewModel.BlockStart.Should().BeNull();
    }

    [Fact]
    public async Task The_period_must_last_at_least_one_night()
    {
        var room = Store.AddRoom("101");
        await SelectAsync(room.Id);
        FillValidBlock();
        _viewModel.BlockEnd = new DateTime(2044, 5, 1);

        _viewModel.IsBlockPeriodValid.Should().BeFalse();
        _viewModel.BlockPeriodError.Should().Be(RoomAvailabilityViewModel.PeriodRuleMessage);
        _viewModel.AddBlockCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void Both_dates_are_required()
    {
        _viewModel.BlockEnd = new DateTime(2044, 5, 4);

        _viewModel.BlockPeriodError.Should().Be(RoomAvailabilityViewModel.MissingDatesMessage);
    }

    [Fact]
    public async Task A_blank_reason_is_refused_before_saving()
    {
        var room = Store.AddRoom("101");
        await SelectAsync(room.Id);
        FillValidBlock("   ");

        _viewModel.BlockReasonError.Should().Be(RoomAvailabilityViewModel.ReasonRuleMessage);
        _viewModel.AddBlockCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task An_overlap_with_reservations_is_reported_and_the_form_is_kept()
    {
        var room = Store.AddRoom("101");
        await SelectAsync(room.Id);
        FillValidBlock();
        Store.NextError = RoomAvailabilityError.ReservationsOverlap;

        await _viewModel.AddBlockCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(RoomAvailabilityViewModel.ReservationsOverlapMessage);
        _viewModel.BlockReason.Should().Be("Peinture");
        _viewModel.Blocks.Should().BeEmpty();
    }

    [Fact]
    public async Task Deactivating_a_room_with_upcoming_reservations_is_refused()
    {
        var room = Store.AddRoom("101", upcomingReservations: 1);
        await SelectAsync(room.Id);

        await _viewModel.ToggleActiveCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(RoomAvailabilityViewModel.HasUpcomingReservationsMessage);
        _viewModel.Rooms.Single().IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task A_room_can_be_deactivated_then_reactivated()
    {
        var room = Store.AddRoom("101");
        await SelectAsync(room.Id);
        _viewModel.ToggleActiveLabel.Should().Be("Désactiver la chambre");

        await _viewModel.ToggleActiveCommand.ExecuteAsync();

        _viewModel.StatusMessage.Should().Be("Chambre 101 désactivée.");
        _viewModel.ToggleActiveLabel.Should().Be("Réactiver la chambre");
        _viewModel.Rooms.Single().IsActive.Should().BeFalse();

        await _viewModel.ToggleActiveCommand.ExecuteAsync();

        _viewModel.StatusMessage.Should().Be("Chambre 101 réactivée.");
        _viewModel.Rooms.Single().IsActive.Should().BeTrue();
    }

    [Fact]
    public async Task Removing_a_block_needs_confirmation()
    {
        var room = Store.AddRoom("101");
        Store.AddBlock(room.Id, new DateOnly(2044, 5, 1), new DateOnly(2044, 5, 4), "Peinture");
        await SelectAsync(room.Id);
        _viewModel.SelectedBlock = _viewModel.Blocks.Single();

        _viewModel.ConfirmRemove = _ => false;
        await _viewModel.RemoveBlockCommand.ExecuteAsync();
        _viewModel.Blocks.Should().ContainSingle();

        _viewModel.ConfirmRemove = _ => true;
        await _viewModel.RemoveBlockCommand.ExecuteAsync();
        await _viewModel.BlocksLoading;

        _viewModel.StatusMessage.Should().Be("Blocage supprimé.");
        _viewModel.Blocks.Should().BeEmpty();
    }

    [Fact]
    public async Task A_block_that_has_ended_cannot_be_removed()
    {
        var room = Store.AddRoom("101");
        Store.AddBlock(room.Id, new DateOnly(2044, 5, 1), new DateOnly(2044, 5, 4), "Peinture");
        await SelectAsync(room.Id);
        _viewModel.SelectedBlock = _viewModel.Blocks.Single();
        Store.NextError = RoomAvailabilityError.BlockAlreadyEnded;

        await _viewModel.RemoveBlockCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(RoomAvailabilityViewModel.BlockAlreadyEndedMessage);
    }

    [Fact]
    public void Room_actions_stay_disabled_until_a_room_is_chosen()
    {
        FillValidBlock();

        _viewModel.FormTitle.Should().Be("Choisissez une chambre");
        _viewModel.ToggleActiveCommand.CanExecute(null).Should().BeFalse();
        _viewModel.AddBlockCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task A_failed_load_shows_the_message_without_crashing()
    {
        Store.ThrowOnLoad = new InvalidOperationException("base injoignable");

        await _viewModel.LoadAsync();

        _viewModel.ErrorMessage.Should().Be(RoomAvailabilityViewModel.LoadErrorMessage);
        _viewModel.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task An_employee_sees_the_access_message_and_no_service_call_is_made()
    {
        _host.Session.SignOut();
        _host.SignInEmployee();
        var employeeView = new RoomAvailabilityViewModel(_host.ScopeFactory, _host.Session, _logger);

        await employeeView.LoadAsync();

        employeeView.ShowAccessDenied.Should().BeTrue();
        employeeView.AccessMessage.Should().Be(RoomAvailabilityViewModel.NotAdminMessage);
        employeeView.ShowEmptyState.Should().BeFalse();
        Store.Calls.Should().Be(0);
    }

    [Fact]
    public async Task An_administrator_sees_the_empty_message_when_there_are_no_rooms()
    {
        await _viewModel.LoadAsync();

        _viewModel.ShowEmptyState.Should().BeTrue();
        _viewModel.CountLabel.Should().Be("Aucune chambre enregistrée");
    }
}
