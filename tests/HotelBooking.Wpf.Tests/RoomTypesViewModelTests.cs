using FluentAssertions;
using HotelBooking.Application.Rooms;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class RoomTypesViewModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly RecordingLogger<RoomTypesViewModel> _logger = new();
    private readonly RoomTypesViewModel _viewModel;

    public RoomTypesViewModelTests()
    {
        _host.SignInAdmin();
        _viewModel = new RoomTypesViewModel(_host.ScopeFactory, _host.Session, _logger);
    }

    public void Dispose() => _host.Dispose();

    private FakeRoomTypes Store => _host.RoomTypes;

    private RoomTypeAdminDto Stored(string name) => _viewModel.RoomTypes.Single(t => t.Name == name);

    [Fact]
    public async Task Load_lists_types_by_price_with_room_and_image_counts()
    {
        Store.Add("Suite", 4, 220m, rooms: 2, images: 2);
        Store.Add("Simple", 1, 75m, rooms: 3, images: 1);

        await _viewModel.LoadAsync();

        _viewModel.RoomTypes.Select(t => t.Name).Should().Equal("Simple", "Suite");
        _viewModel.RoomTypes[0].RoomCount.Should().Be(3);
        _viewModel.RoomTypes[0].ImageCount.Should().Be(1);
        _viewModel.CountLabel.Should().Be("2 types de chambre");
        _viewModel.IsEmpty.Should().BeFalse();
    }

    [Fact]
    public async Task Selecting_a_type_fills_the_form_with_a_french_price()
    {
        Store.Add("Double", 2, 129.5m, "Lit double", rooms: 2, images: 1);
        await _viewModel.LoadAsync();

        _viewModel.SelectedRoomType = Stored("Double");

        _viewModel.Name.Should().Be("Double");
        _viewModel.CapacityText.Should().Be("2");
        _viewModel.PriceText.Should().Be("129,50");
        _viewModel.Description.Should().Be("Lit double");
        _viewModel.FormTitle.Should().Be("Type Double");
        _viewModel.IsEditing.Should().BeTrue();
    }

    [Fact]
    public async Task Creating_a_type_adds_it_to_the_list_and_selects_it()
    {
        await _viewModel.LoadAsync();
        _viewModel.NewCommand.Execute(null);
        _viewModel.Name = "  Vue mer  ";
        _viewModel.CapacityText = "2";
        _viewModel.PriceText = "150,00";
        _viewModel.Description = "   ";

        await _viewModel.SaveCommand.ExecuteAsync();

        _viewModel.StatusMessage.Should().Be("Type « Vue mer » créé.");
        _viewModel.ErrorMessage.Should().BeNull();
        _viewModel.RoomTypes.Should().ContainSingle(t => t.Name == "Vue mer" && t.PricePerNight == 150m);
        _viewModel.SelectedRoomType?.Name.Should().Be("Vue mer");
    }

    [Fact]
    public async Task Editing_a_type_updates_its_price_and_keeps_its_room_count()
    {
        Store.Add("Simple", 1, 75m, rooms: 3);
        await _viewModel.LoadAsync();
        _viewModel.SelectedRoomType = Stored("Simple");
        _viewModel.PriceText = "80,00";

        await _viewModel.SaveCommand.ExecuteAsync();

        _viewModel.StatusMessage.Should().Be("Type « Simple » modifié.");
        _viewModel.RoomTypes.Should().ContainSingle(t => t.Name == "Simple" && t.PricePerNight == 80m && t.RoomCount == 3);
    }

    [Fact]
    public async Task A_name_used_by_another_type_is_reported_and_nothing_changes()
    {
        Store.Add("Suite", 4, 220m);
        Store.Add("Simple", 1, 75m);
        await _viewModel.LoadAsync();
        _viewModel.SelectedRoomType = Stored("Simple");
        _viewModel.Name = "Suite";

        await _viewModel.SaveCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(RoomTypesViewModel.NameAlreadyUsedMessage);
        _viewModel.RoomTypes.Should().Contain(t => t.Name == "Simple" && t.PricePerNight == 75m);
    }

    [Fact]
    public void Save_stays_disabled_and_explains_an_invalid_price()
    {
        _viewModel.Name = "Test";
        _viewModel.CapacityText = "2";
        _viewModel.PriceText = "0";

        _viewModel.IsPriceValid.Should().BeFalse();
        _viewModel.PriceError.Should().Be(RoomTypesViewModel.PriceRuleMessage);
        _viewModel.SaveCommand.CanExecute(null).Should().BeFalse();
    }

    [Theory]
    [InlineData("129,5", true)]
    [InlineData("129.50", true)]
    [InlineData("12,345", false)]
    [InlineData("abc", false)]
    [InlineData("-10", false)]
    public void Price_accepts_a_comma_or_a_point_and_at_most_two_decimals(string text, bool expected)
    {
        _viewModel.PriceText = text;

        _viewModel.IsPriceValid.Should().Be(expected);
    }

    [Fact]
    public void A_blank_name_and_an_out_of_range_capacity_are_refused()
    {
        _viewModel.Name = "   ";
        _viewModel.NameError.Should().Be(RoomTypesViewModel.NameRuleMessage);

        _viewModel.CapacityText = "11";
        _viewModel.CapacityError.Should().Be(RoomTypesViewModel.CapacityRuleMessage);
        _viewModel.IsFormValid.Should().BeFalse();
    }

    [Fact]
    public async Task New_clears_the_form_and_the_selection()
    {
        Store.Add("Simple", 1, 75m);
        await _viewModel.LoadAsync();
        _viewModel.SelectedRoomType = Stored("Simple");

        _viewModel.NewCommand.Execute(null);

        _viewModel.SelectedRoomType.Should().BeNull();
        _viewModel.Name.Should().BeEmpty();
        _viewModel.PriceText.Should().BeEmpty();
        _viewModel.FormTitle.Should().Be("Nouveau type de chambre");
    }

    [Fact]
    public async Task A_failed_load_shows_the_message_without_crashing()
    {
        Store.ThrowOnLoad = new InvalidOperationException("base injoignable");

        await _viewModel.LoadAsync();

        _viewModel.ErrorMessage.Should().Be(RoomTypesViewModel.LoadErrorMessage);
        _viewModel.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task A_technical_failure_on_save_shows_the_operation_message_and_logs_ids_only()
    {
        Store.ThrowOnSave = new InvalidOperationException("boom");
        _viewModel.Name = "Confidentiel";
        _viewModel.CapacityText = "2";
        _viewModel.PriceText = "99,00";

        await _viewModel.SaveCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(RoomTypesViewModel.OperationErrorMessage);
        _logger.AllText.Should().NotContain("Confidentiel");
    }

    [Fact]
    public async Task An_employee_sees_the_access_message_and_no_service_call_is_made()
    {
        _host.Session.SignOut();
        _host.SignInEmployee();
        var employeeView = new RoomTypesViewModel(_host.ScopeFactory, _host.Session, _logger);

        await employeeView.LoadAsync();

        employeeView.ShowAccessDenied.Should().BeTrue();
        employeeView.AccessMessage.Should().Be(RoomTypesViewModel.NotAdminMessage);
        employeeView.ShowEmptyState.Should().BeFalse();
        Store.Calls.Should().Be(0);
    }

    [Fact]
    public async Task An_administrator_sees_the_empty_message_when_there_are_no_types()
    {
        await _viewModel.LoadAsync();

        _viewModel.ShowEmptyState.Should().BeTrue();
        _viewModel.CountLabel.Should().Be("Aucun type de chambre enregistré");
    }
}
