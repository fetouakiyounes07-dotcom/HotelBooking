using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class StaffViewModelTests : IDisposable
{
    private const string StrongPassword = "Mot-de-passe-test-2044";

    private readonly TestHost _host = new();

    public void Dispose() => _host.Dispose();

    private StaffViewModel CreateViewModel()
        => new(_host.ScopeFactory, _host.Session, new RecordingLogger<StaffViewModel>());

    private static void FillValidForm(StaffViewModel vm, string email)
    {
        vm.NewEmail = email;
        vm.NewFirstName = "Nadia";
        vm.NewLastName = "Benali";
        vm.NewPassword = StrongPassword;
        vm.NewRole = UserRole.Employee;
    }

    [Fact]
    public async Task An_admin_sees_the_staff_list_and_its_count()
    {
        _host.Staff.AddStaff(1, "Camille", "Martin", "camille@example.test", UserRole.Admin);
        _host.Staff.AddStaff(7, "Nadia", "Benali", "nadia@example.test");
        _host.SignInAdmin();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.Members.Should().HaveCount(2);
        vm.CountLabel.Should().Be("2 comptes");
    }

    [Fact]
    public async Task An_employee_gets_the_access_message_and_no_staff_data()
    {
        _host.Staff.AddStaff(7, "Nadia", "Benali", "nadia@example.test");
        _host.SignInEmployee();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.AccessMessage.Should().Be(StaffViewModel.NotAdminMessage);
        vm.Members.Should().BeEmpty();
        _host.Staff.Calls.Should().Be(0);
    }

    [Fact]
    public async Task A_valid_form_creates_an_employee_and_clears_the_password()
    {
        _host.SignInAdmin();
        var vm = CreateViewModel();
        await vm.LoadAsync();
        FillValidForm(vm, "Nadia.Benali@Example.test");
        vm.CreateCommand.CanExecute(null).Should().BeTrue();

        await vm.CreateCommand.ExecuteAsync();

        vm.StatusMessage.Should().Be(StaffViewModel.CreatedMessage);
        vm.Members.Should().Contain(r => r.Member.Email == "nadia.benali@example.test" && r.RoleLabel == "Employé");
        vm.NewPassword.Should().BeEmpty();
        vm.NewEmail.Should().BeEmpty();
    }

    [Fact]
    public void A_short_password_blocks_the_creation()
    {
        _host.SignInAdmin();
        var vm = CreateViewModel();
        FillValidForm(vm, "nadia@example.test");
        vm.NewPassword = "court";

        vm.CreateCommand.CanExecute(null).Should().BeFalse();
        vm.FormError.Should().Be(StaffViewModel.PasswordRuleMessage);
    }

    [Fact]
    public void A_client_role_cannot_be_chosen_here()
    {
        _host.SignInAdmin();
        var vm = CreateViewModel();
        FillValidForm(vm, "nadia@example.test");
        vm.NewRole = UserRole.Customer;

        vm.CreateCommand.CanExecute(null).Should().BeFalse();
        vm.FormError.Should().Be(StaffViewModel.InvalidRoleMessage);
    }

    [Fact]
    public async Task A_used_email_is_reported_and_the_form_is_kept()
    {
        _host.Staff.AddStaff(2, "Yanis", "Haddad", "nadia.benali@example.test");
        _host.SignInAdmin();
        var vm = CreateViewModel();
        await vm.LoadAsync();
        FillValidForm(vm, "nadia.benali@example.test");

        await vm.CreateCommand.ExecuteAsync();

        vm.ErrorMessage.Should().Be(StaffViewModel.EmailUsedMessage);
        vm.NewEmail.Should().Be("nadia.benali@example.test", "le formulaire reste rempli pour une correction");
    }

    [Fact]
    public async Task Deactivating_a_selected_employee_updates_the_list()
    {
        _host.Staff.AddStaff(1, "Camille", "Martin", "camille@example.test", UserRole.Admin);
        _host.Staff.AddStaff(7, "Nadia", "Benali", "nadia@example.test");
        _host.SignInAdmin();
        var vm = CreateViewModel();
        await vm.LoadAsync();
        vm.SelectedRow = vm.Members.Single(r => r.Member.Id == 7);
        vm.ToggleActiveLabel.Should().Be("Désactiver le compte");

        await vm.ToggleActiveCommand.ExecuteAsync();

        vm.Members.Single(r => r.Member.Id == 7).StatusLabel.Should().Be("Désactivé");
        vm.ToggleActiveLabel.Should().Be("Réactiver le compte");
        vm.StatusMessage.Should().Be("Compte désactivé.");
    }

    [Fact]
    public async Task The_own_account_cannot_be_deactivated()
    {
        _host.Staff.AddStaff(1, "Camille", "Martin", "camille@example.test", UserRole.Admin);
        _host.SignInAdmin(userId: 1);
        var vm = CreateViewModel();
        await vm.LoadAsync();
        vm.SelectedRow = vm.Members.Single();

        vm.ToggleActiveCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Search_filters_the_list()
    {
        _host.Staff.AddStaff(7, "Nadia", "Benali", "nadia@example.test");
        _host.Staff.AddStaff(8, "Yanis", "Haddad", "yanis@example.test");
        _host.SignInAdmin();
        var vm = CreateViewModel();
        await vm.LoadAsync();

        vm.SearchText = "haddad";
        await vm.SearchCommand.ExecuteAsync();

        vm.Members.Should().ContainSingle(r => r.Member.LastName == "Haddad");
    }

    [Fact]
    public async Task A_technical_failure_on_load_shows_the_load_message()
    {
        _host.Staff.ThrowOnLoad = new InvalidOperationException("panne simulée");
        _host.SignInAdmin();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.ErrorMessage.Should().Be(StaffViewModel.LoadErrorMessage);
    }

    [Fact]
    public void An_employee_cannot_create_an_account()
    {
        _host.SignInEmployee();
        var vm = CreateViewModel();
        FillValidForm(vm, "nadia@example.test");

        vm.CreateCommand.CanExecute(null).Should().BeFalse();
    }
}
