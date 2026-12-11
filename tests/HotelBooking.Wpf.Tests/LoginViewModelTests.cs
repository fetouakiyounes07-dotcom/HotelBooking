using FluentAssertions;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class LoginViewModelTests : IDisposable
{
    private const string Email = "camille.martin@hotel.example";
    private const string Password = "MotDePasseSolide1";

    private readonly TestHost _host = new();
    private readonly RecordingLogger<LoginViewModel> _logger = new();
    private readonly LoginViewModel _viewModel;
    private int _signedInCount;

    public LoginViewModelTests()
    {
        _viewModel = new LoginViewModel(_host.ScopeFactory, _host.Session, _logger);
        _viewModel.SignedIn += (_, _) => _signedInCount++;
    }

    public void Dispose() => _host.Dispose();

    private Task LoginAsync(string email, string password)
    {
        _viewModel.Email = email;
        _viewModel.Password = password;
        return _viewModel.LoginCommand.ExecuteAsync();
    }

    [Theory]
    [InlineData("", "")]
    [InlineData(Email, "")]
    [InlineData("   ", Password)]
    public void Login_command_is_disabled_until_email_and_password_are_entered(string email, string password)
    {
        _viewModel.Email = email;
        _viewModel.Password = password;

        _viewModel.LoginCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public void Login_command_is_enabled_with_email_and_password()
    {
        _viewModel.Email = Email;
        _viewModel.Password = Password;

        _viewModel.LoginCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public void Entering_credentials_raises_CanExecuteChanged()
    {
        var raised = 0;
        _viewModel.LoginCommand.CanExecuteChanged += (_, _) => raised++;

        _viewModel.Email = Email;
        _viewModel.Password = Password;

        raised.Should().Be(2);
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    public async Task Admin_account_signs_in(UserRole role)
    {
        _host.Accounts.Add(Email, Password, role, id: 42);

        await LoginAsync(Email, Password);

        _host.Session.Current.Should().NotBeNull();
        _host.Session.Current!.UserId.Should().Be(42);
        _host.Session.Current.Role.Should().Be(role);
        _host.Session.Current.DisplayName.Should().Be("Camille Martin");
        _signedInCount.Should().Be(1);
        _viewModel.ErrorMessage.Should().BeNull();
        _viewModel.HasError.Should().BeFalse();
    }

    [Fact]
    public async Task Wrong_password_shows_generic_message()
    {
        _host.Accounts.Add(Email, Password, UserRole.Employee, id: 42);

        await LoginAsync(Email, "MauvaisMotDePasse");

        _viewModel.ErrorMessage.Should().Be(LoginViewModel.InvalidCredentialsMessage);
        _viewModel.HasError.Should().BeTrue();
        _host.Session.Current.Should().BeNull();
        _signedInCount.Should().Be(0);
    }

    [Fact]
    public async Task Unknown_email_shows_the_same_generic_message()
    {
        await LoginAsync("inconnu@hotel.example", Password);

        _viewModel.ErrorMessage.Should().Be(LoginViewModel.InvalidCredentialsMessage);
        _host.Session.Current.Should().BeNull();
    }

    [Fact]
    public async Task Customer_account_is_refused_with_a_clear_message()
    {
        _host.Accounts.Add(Email, Password, UserRole.Customer, id: 5);

        await LoginAsync(Email, Password);

        _viewModel.ErrorMessage.Should().Be(LoginViewModel.CustomerAccountMessage);
        _viewModel.ErrorMessage.Should().NotBe(LoginViewModel.InvalidCredentialsMessage);
        _host.Session.Current.Should().BeNull();
        _signedInCount.Should().Be(0);
    }

    [Fact]
    public async Task Employee_account_is_refused_with_a_clear_message()
    {
        _host.Accounts.Add(Email, Password, UserRole.Employee, id: 9);

        await LoginAsync(Email, Password);

        _viewModel.ErrorMessage.Should().Be(LoginViewModel.EmployeeAccountMessage);
        _host.Session.Current.Should().BeNull();
        _signedInCount.Should().Be(0);
    }

    [Fact]
    public async Task Password_is_cleared_after_each_attempt()
    {
        await LoginAsync(Email, "MauvaisMotDePasse");

        _viewModel.Password.Should().BeEmpty();
        _viewModel.LoginCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task New_attempt_clears_the_previous_error()
    {
        _host.Accounts.Add(Email, Password, UserRole.Admin, id: 1);
        await LoginAsync(Email, "MauvaisMotDePasse");

        await LoginAsync(Email, Password);

        _viewModel.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task Technical_failure_shows_an_error_and_does_not_sign_in()
    {
        _host.Accounts.ThrowOnVerify = new InvalidOperationException("Base injoignable");

        await LoginAsync(Email, Password);

        _viewModel.ErrorMessage.Should().Be(LoginViewModel.TechnicalErrorMessage);
        _viewModel.IsBusy.Should().BeFalse();
        _viewModel.LoginCommand.IsRunning.Should().BeFalse();
        _host.Session.Current.Should().BeNull();
    }

    [Fact]
    public async Task Logs_contain_the_account_id_but_never_the_email_or_names()
    {
        _host.Accounts.Add(Email, Password, UserRole.Customer, id: 5, firstName: "Alice", lastName: "Durand");
        await LoginAsync(Email, Password);
        _host.Accounts.Add("staff@hotel.example", Password, UserRole.Employee, id: 6, firstName: "Bruno", lastName: "Petit");
        await LoginAsync("staff@hotel.example", Password);

        _logger.Entries.Should().NotBeEmpty();
        _logger.AllText.Should().Contain("5").And.Contain("6");
        foreach (var forbidden in new[] { Email, "staff@hotel.example", "Alice", "Durand", "Bruno", "Petit", Password })
        {
            _logger.AllText.Should().NotContain(forbidden);
        }
    }
}
