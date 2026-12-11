using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class MainViewModelTests : IDisposable
{
    private const string Email = "camille.martin@hotel.example";
    private const string Password = "MotDePasseSolide1";

    private readonly TestHost _host = new();
    private readonly MainViewModel _viewModel;

    public MainViewModelTests()
    {
        _viewModel = new MainViewModel(
            () => new LoginViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<LoginViewModel>()),
            () => new SpaRequestsViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<SpaRequestsViewModel>()),
            () => new RestaurantTablesViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<RestaurantTablesViewModel>()),
            () => new CustomersViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<CustomersViewModel>()),
            () => new ReservationsViewModel(_host.ScopeFactory, _host.Session, _host.FileDialog, _host.SaveDialog, new RecordingLogger<ReservationsViewModel>()),
            () => new RoomTypesViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<RoomTypesViewModel>()),
            () => new RoomAvailabilityViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<RoomAvailabilityViewModel>()),
            () => new PaymentsViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<PaymentsViewModel>()),
            () => new DashboardViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<DashboardViewModel>()),
            () => new StaffViewModel(_host.ScopeFactory, _host.Session, new RecordingLogger<StaffViewModel>()),
            () => new ImportViewModel(_host.ScopeFactory, _host.Session, _host.FileOpenDialog, new RecordingLogger<ImportViewModel>()),
            _host.Session,
            new RecordingLogger<MainViewModel>());
    }

    public void Dispose() => _host.Dispose();

    private async Task SignInAsync(UserRole role)
    {
        _host.Accounts.Add(Email, Password, role, id: 42);
        var login = (LoginViewModel)_viewModel.CurrentView;
        login.Email = Email;
        login.Password = Password;
        await login.LoginCommand.ExecuteAsync();
        await _viewModel.SpaRequestsLoading;
    }

    [Fact]
    public void Starts_on_the_login_screen()
    {
        _viewModel.CurrentView.Should().BeOfType<LoginViewModel>();
        _viewModel.IsSignedIn.Should().BeFalse();
        _viewModel.LogoutCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Administrator_sign_in_opens_the_spa_requests_screen_and_loads_the_first_page()
    {
        _host.SpaBackOffice.AddPending(1, new DateOnly(2026, 12, 15), new TimeOnly(10, 0));

        await SignInAsync(UserRole.Admin);

        var screen = _viewModel.CurrentView.Should().BeOfType<SpaRequestsViewModel>().Subject;
        screen.Requests.Should().ContainSingle();
        _viewModel.IsSignedIn.Should().BeTrue();
        _viewModel.StaffDisplayName.Should().Be("Camille Martin");
        _viewModel.LogoutCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Administrator_can_open_the_customers_screen()
    {
        _host.Customers.Add("Alice", "Durand", "alice@example.test");
        await SignInAsync(UserRole.Admin);

        _viewModel.ShowCustomersCommand.Execute(null);
        await _viewModel.CustomersLoading;

        var screen = _viewModel.CurrentView.Should().BeOfType<CustomersViewModel>().Subject;
        screen.Customers.Should().ContainSingle();
    }

    [Fact]
    public async Task Administrator_can_open_the_room_types_screen()
    {
        _host.RoomTypes.Add("Simple", 1, 75m);
        await SignInAsync(UserRole.Admin);

        _viewModel.ShowRoomTypesCommand.Execute(null);
        await _viewModel.RoomTypesLoading;

        var screen = _viewModel.CurrentView.Should().BeOfType<RoomTypesViewModel>().Subject;
        screen.RoomTypes.Should().ContainSingle();
    }

    [Fact]
    public async Task Administrator_can_open_the_room_availability_screen()
    {
        _host.RoomAvailability.AddRoom("101");
        await SignInAsync(UserRole.Admin);

        _viewModel.ShowRoomAvailabilityCommand.Execute(null);
        await _viewModel.RoomAvailabilityLoading;

        var screen = _viewModel.CurrentView.Should().BeOfType<RoomAvailabilityViewModel>().Subject;
        screen.Rooms.Should().ContainSingle();
    }

    [Fact]
    public async Task Employee_stays_on_the_login_screen_with_a_clear_message()
    {
        await SignInAsync(UserRole.Employee);

        var login = _viewModel.CurrentView.Should().BeOfType<LoginViewModel>().Subject;
        login.ErrorMessage.Should().Be(LoginViewModel.EmployeeAccountMessage);
        _viewModel.IsSignedIn.Should().BeFalse();
        _host.SpaBackOffice.PageRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task Customer_stays_on_the_login_screen_and_sees_nothing_else()
    {
        await SignInAsync(UserRole.Customer);

        var login = _viewModel.CurrentView.Should().BeOfType<LoginViewModel>().Subject;
        login.ErrorMessage.Should().Be(LoginViewModel.CustomerAccountMessage);
        _viewModel.IsSignedIn.Should().BeFalse();
        _host.SpaBackOffice.PageRequests.Should().BeEmpty();
    }

    [Fact]
    public async Task Administrator_can_switch_between_the_spa_requests_and_the_restaurant_tables_screens()
    {
        _host.RestaurantTables.AddTable("T1", 2);
        await SignInAsync(UserRole.Admin);

        _viewModel.ShowRestaurantTablesCommand.Execute(null);
        await _viewModel.RestaurantTablesLoading;

        var tables = _viewModel.CurrentView.Should().BeOfType<RestaurantTablesViewModel>().Subject;
        tables.Tables.Should().ContainSingle();

        _viewModel.ShowSpaRequestsCommand.Execute(null);
        _viewModel.CurrentView.Should().BeOfType<SpaRequestsViewModel>();
    }

    [Fact]
    public async Task Employee_session_who_opens_the_restaurant_tables_screen_sees_a_clear_access_message()
    {
        _host.RestaurantTables.AddTable("T1", 2);
        _host.SignInEmployee();

        _viewModel.ShowRestaurantTablesCommand.Execute(null);
        await _viewModel.RestaurantTablesLoading;

        var tables = _viewModel.CurrentView.Should().BeOfType<RestaurantTablesViewModel>().Subject;
        tables.ShowAccessDenied.Should().BeTrue();
        tables.AccessMessage.Should().Be(RestaurantTablesViewModel.NotAdminMessage);
        tables.Tables.Should().BeEmpty();
    }

    [Fact]
    public async Task Logout_returns_to_a_fresh_login_screen()
    {
        await SignInAsync(UserRole.Admin);

        _viewModel.LogoutCommand.Execute(null);

        _host.Session.Current.Should().BeNull();
        _viewModel.IsSignedIn.Should().BeFalse();
        _viewModel.StaffDisplayName.Should().BeNull();
        var login = _viewModel.CurrentView.Should().BeOfType<LoginViewModel>().Subject;
        login.Email.Should().BeEmpty();
        login.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task Showing_payments_opens_the_screen_for_a_signed_in_staff_member()
    {
        _host.SignInAdmin();

        _viewModel.ShowPayments();
        await _viewModel.PaymentsLoading;

        _viewModel.CurrentView.Should().BeOfType<PaymentsViewModel>();
    }

    [Fact]
    public async Task Showing_the_dashboard_and_staff_opens_their_screens()
    {
        _host.SignInAdmin();

        _viewModel.ShowDashboard();
        await _viewModel.DashboardLoading;
        _viewModel.CurrentView.Should().BeOfType<DashboardViewModel>();

        _viewModel.ShowStaff();
        await _viewModel.StaffLoading;
        _viewModel.CurrentView.Should().BeOfType<StaffViewModel>();
    }

    [Fact]
    public void Showing_import_opens_its_screen()
    {
        _host.SignInAdmin();

        _viewModel.ShowImport();

        _viewModel.CurrentView.Should().BeOfType<ImportViewModel>();
    }
}
