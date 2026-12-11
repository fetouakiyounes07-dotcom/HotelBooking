using FluentAssertions;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class CustomersViewModelTests : IDisposable
{
    private readonly TestHost _host = new();
    private readonly RecordingLogger<CustomersViewModel> _logger = new();
    private readonly CustomersViewModel _viewModel;

    public CustomersViewModelTests()
    {
        _host.SignInAdmin();
        _viewModel = new CustomersViewModel(_host.ScopeFactory, _host.Session, _logger);
    }

    public void Dispose() => _host.Dispose();

    [Fact]
    public async Task Load_lists_customers_sorted_by_name_with_the_count()
    {
        _host.Customers.Add("Zoé", "Zantar", "zoe@example.test");
        _host.Customers.Add("Alice", "Durand", "alice@example.test");

        await _viewModel.LoadAsync(1);

        _viewModel.Customers.Select(c => c.LastName).Should().Equal("Durand", "Zantar");
        _viewModel.TotalCount.Should().Be(2);
        _viewModel.CountLabel.Should().Be("2 clients");
        _viewModel.ShowEmptyState.Should().BeFalse();
    }

    [Fact]
    public async Task Search_matches_name_and_email_ignoring_case()
    {
        _host.Customers.Add("Alice", "Durand", "alice@example.test");
        _host.Customers.Add("Bruno", "Petit", "bruno.petit@example.test");
        _host.Customers.Add("Chloé", "Martin", "chloe@example.test");

        _viewModel.SearchText = "PETIT";
        await _viewModel.SearchCommand.ExecuteAsync();
        _viewModel.Customers.Should().ContainSingle().Which.FirstName.Should().Be("Bruno");

        _viewModel.SearchText = "chloe@";
        await _viewModel.SearchCommand.ExecuteAsync();
        _viewModel.Customers.Should().ContainSingle().Which.LastName.Should().Be("Martin");
        _viewModel.Page.Should().Be(1);
    }

    [Fact]
    public async Task Pagination_moves_between_pages_within_bounds()
    {
        for (var i = 1; i <= 25; i++)
        {
            _host.Customers.Add($"Prénom{i:00}", $"Nom{i:00}", $"client{i:00}@example.test");
        }

        await _viewModel.LoadAsync(1);

        _viewModel.Customers.Should().HaveCount(CustomersViewModel.PageSize);
        _viewModel.TotalPages.Should().Be(2);
        _viewModel.PreviousPageCommand.CanExecute(null).Should().BeFalse();
        _viewModel.NextPageCommand.CanExecute(null).Should().BeTrue();

        await _viewModel.NextPageCommand.ExecuteAsync();

        _viewModel.Page.Should().Be(2);
        _viewModel.Customers.Should().HaveCount(5);
        _viewModel.NextPageCommand.CanExecute(null).Should().BeFalse();
        _viewModel.PageLabel.Should().Be("Page 2 sur 2");
    }

    [Fact]
    public async Task Employee_sees_the_access_message_and_no_customer()
    {
        _host.Customers.Add("Alice", "Durand", "alice@example.test");
        _host.Session.SignOut();
        _host.SignInEmployee();
        var screen = new CustomersViewModel(_host.ScopeFactory, _host.Session, _logger);

        await screen.LoadAsync(1);

        screen.ShowAccessDenied.Should().BeTrue();
        screen.AccessMessage.Should().Be(CustomersViewModel.NotAdminMessage);
        screen.Customers.Should().BeEmpty();
        screen.SearchCommand.CanExecute(null).Should().BeFalse();
        screen.ShowEmptyState.Should().BeFalse();
    }

    [Fact]
    public async Task Empty_search_result_shows_the_no_match_message_once_loaded()
    {
        _host.Customers.Add("Alice", "Durand", "alice@example.test");
        _viewModel.SearchText = "introuvable";

        await _viewModel.SearchCommand.ExecuteAsync();

        _viewModel.ShowEmptyState.Should().BeTrue();
        _viewModel.ShowLoadingState.Should().BeFalse();
        _viewModel.CountLabel.Should().Be("Aucun client ne correspond à la recherche");
    }

    [Fact]
    public async Task Load_failure_shows_the_message_and_keeps_the_screen_usable()
    {
        _host.Customers.ThrowOnLoad = new InvalidOperationException("base injoignable (simulé)");

        await _viewModel.LoadAsync(1);

        _viewModel.ErrorMessage.Should().Be(CustomersViewModel.LoadErrorMessage);
        _viewModel.ShowEmptyState.Should().BeFalse();
        _viewModel.IsBusy.Should().BeFalse();
        _viewModel.RefreshCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Logs_never_contain_the_searched_text_or_personal_details()
    {
        _host.Customers.Add("Alice", "Durand", "alice@example.test");
        _viewModel.SearchText = "alice";
        _host.Customers.ThrowOnLoad = new InvalidOperationException("base injoignable (simulé)");

        await _viewModel.SearchCommand.ExecuteAsync();

        _logger.Entries.Should().NotBeEmpty();
        foreach (var forbidden in new[] { "alice", "Alice", "Durand", "alice@example.test" })
        {
            _logger.AllText.Should().NotContain(forbidden);
        }
    }
}
