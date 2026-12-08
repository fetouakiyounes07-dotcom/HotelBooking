using FluentAssertions;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Rules;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class SpaRequestsViewModelTests : IDisposable
{
    private const int StaffUserId = 7;
    private static readonly DateOnly Day = new(2026, 12, 15);

    private readonly TestHost _host = new();
    private readonly RecordingLogger<SpaRequestsViewModel> _logger = new();
    private readonly SpaRequestsViewModel _viewModel;

    public SpaRequestsViewModelTests()
    {
        _host.SignInEmployee(StaffUserId);
        _viewModel = new SpaRequestsViewModel(_host.ScopeFactory, _host.Session, _logger);
    }

    public void Dispose() => _host.Dispose();

    private FakeSpaBackOffice Store => _host.SpaBackOffice;

    private async Task<PendingSpaRequestDto> LoadAndSelectAsync(int id)
    {
        await _viewModel.LoadAsync(1);
        var item = _viewModel.Requests.Single(r => r.Id == id);
        _viewModel.SelectedRequest = item;
        return item;
    }

    [Fact]
    public async Task Load_shows_pending_requests_sorted_by_date_then_time()
    {
        Store.AddPending(1, Day.AddDays(1), new TimeOnly(9, 0));
        Store.AddPending(2, Day, new TimeOnly(16, 0));
        Store.AddPending(3, Day, new TimeOnly(10, 30));

        await _viewModel.LoadAsync(1);

        _viewModel.Requests.Select(r => r.Id).Should().Equal(3, 2, 1);
        _viewModel.TotalCount.Should().Be(3);
        _viewModel.CountLabel.Should().Be("3 demandes en attente");
        _viewModel.IsEmpty.Should().BeFalse();
        Store.PageRequests.Should().Equal((1, SpaRequestsViewModel.PageSize));
    }

    [Fact]
    public async Task Load_with_no_pending_request_shows_empty_state()
    {
        await _viewModel.LoadAsync(1);

        _viewModel.Requests.Should().BeEmpty();
        _viewModel.IsEmpty.Should().BeTrue();
        _viewModel.CountLabel.Should().Be("Aucune demande en attente");
        _viewModel.PageLabel.Should().Be("Page 1 sur 1");
    }

    [Fact]
    public async Task Load_failure_shows_an_error()
    {
        Store.ThrowOnLoad = new InvalidOperationException("Base injoignable");

        await _viewModel.LoadAsync(1);

        _viewModel.ErrorMessage.Should().Be(SpaRequestsViewModel.LoadErrorMessage);
        _viewModel.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task Decision_commands_require_a_selected_request()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await _viewModel.LoadAsync(1);

        _viewModel.ConfirmCommand.CanExecute(null).Should().BeFalse();
        _viewModel.DeclineCommand.CanExecute(null).Should().BeFalse();

        _viewModel.SelectedRequest = _viewModel.Requests[0];

        _viewModel.ConfirmCommand.CanExecute(null).Should().BeTrue();
        _viewModel.DeclineCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Confirm_calls_the_service_with_the_connected_staff_id_and_removes_the_row()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        Store.AddPending(2, Day, new TimeOnly(11, 0));
        await LoadAndSelectAsync(1);

        await _viewModel.ConfirmCommand.ExecuteAsync();

        Store.Decisions.Should().Equal(("confirm", 1, StaffUserId, (string?)null));
        _viewModel.Requests.Select(r => r.Id).Should().Equal(2);
        _viewModel.TotalCount.Should().Be(1);
        _viewModel.SelectedRequest.Should().BeNull();
        _viewModel.StatusMessage.Should().Be(
            "Demande n° 1 du 15/12/2026 à 10:00 confirmée. Le client est prévenu par e-mail.");
        _viewModel.HasStatus.Should().BeTrue();
        _viewModel.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task Decline_sends_the_trimmed_reason_removes_the_row_and_clears_the_reason()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);
        _viewModel.DeclineReason = "  Spa complet ce jour-là  ";

        await _viewModel.DeclineCommand.ExecuteAsync();

        Store.Decisions.Should().Equal(("decline", 1, StaffUserId, "Spa complet ce jour-là"));
        _viewModel.Requests.Should().BeEmpty();
        _viewModel.IsEmpty.Should().BeTrue();
        _viewModel.DeclineReason.Should().BeEmpty();
        _viewModel.StatusMessage.Should().Be(
            "Demande n° 1 du 15/12/2026 à 10:00 refusée. Le client est prévenu par e-mail.");
    }

    [Fact]
    public async Task Decline_without_reason_sends_null()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);
        _viewModel.DeclineReason = "   ";

        await _viewModel.DeclineCommand.ExecuteAsync();

        Store.Decisions.Should().Equal(("decline", 1, StaffUserId, (string?)null));
    }

    [Fact]
    public async Task Reason_longer_than_the_limit_disables_decline_and_shows_an_error()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);

        _viewModel.DeclineReason = new string('x', SpaRequestStatusRules.MaxDeclineReasonLength + 1);

        _viewModel.IsDeclineReasonValid.Should().BeFalse();
        _viewModel.DeclineReasonError.Should().Be(SpaRequestsViewModel.ReasonTooLongMessage);
        _viewModel.DeclineCommand.CanExecute(null).Should().BeFalse();
        _viewModel.ConfirmCommand.CanExecute(null).Should().BeTrue();

        await _viewModel.DeclineCommand.ExecuteAsync();
        Store.Decisions.Should().BeEmpty();
    }

    [Fact]
    public async Task Reason_at_the_limit_after_trimming_is_accepted()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);

        _viewModel.DeclineReason = "  " + new string('x', SpaRequestStatusRules.MaxDeclineReasonLength) + "  ";

        _viewModel.DeclineReasonLength.Should().Be(SpaRequestStatusRules.MaxDeclineReasonLength);
        _viewModel.IsDeclineReasonValid.Should().BeTrue();
        _viewModel.DeclineReasonError.Should().BeNull();
        _viewModel.DeclineCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Request_already_decided_elsewhere_is_removed_with_a_message()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        Store.AddPending(2, Day, new TimeOnly(11, 0));
        await LoadAndSelectAsync(1);
        Store.RemovePending(1); // traitée par un collègue entre-temps

        await _viewModel.ConfirmCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(SpaRequestsViewModel.AlreadyDecidedMessage);
        _viewModel.StatusMessage.Should().BeNull();
        _viewModel.Requests.Select(r => r.Id).Should().Equal(2);
    }

    [Fact]
    public async Task Request_not_found_is_removed_with_a_message()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);
        Store.RemovePending(1); // supprimée entre-temps
        Store.NextError = SpaRequestDecisionError.RequestNotFound;

        await _viewModel.DeclineCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(SpaRequestsViewModel.RequestNotFoundMessage);
        _viewModel.Requests.Select(r => r.Id).Should().NotContain(1);
    }

    [Fact]
    public async Task Staff_no_longer_allowed_keeps_the_row_and_shows_a_message()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);
        Store.NextError = SpaRequestDecisionError.StaffNotAllowed;

        await _viewModel.ConfirmCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(SpaRequestsViewModel.StaffNotAllowedMessage);
        _viewModel.Requests.Select(r => r.Id).Should().Equal(1);
    }

    [Fact]
    public async Task Reason_refused_by_the_service_shows_the_length_message()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);
        Store.NextError = SpaRequestDecisionError.ReasonTooLong;

        await _viewModel.DeclineCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(SpaRequestsViewModel.ReasonTooLongMessage);
        _viewModel.Requests.Should().ContainSingle();
    }

    [Fact]
    public async Task Technical_failure_during_decision_keeps_the_row_and_shows_an_error()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);
        Store.ThrowOnDecision = new InvalidOperationException("Base injoignable");

        await _viewModel.ConfirmCommand.ExecuteAsync();

        _viewModel.ErrorMessage.Should().Be(SpaRequestsViewModel.DecisionErrorMessage);
        _viewModel.Requests.Should().ContainSingle();
        _viewModel.IsBusy.Should().BeFalse();
        _viewModel.ConfirmCommand.IsRunning.Should().BeFalse();
    }

    [Fact]
    public async Task Decision_without_a_connected_staff_member_is_not_sent()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);
        _host.Session.SignOut();

        await _viewModel.ConfirmCommand.ExecuteAsync();

        Store.Decisions.Should().BeEmpty();
        _viewModel.ErrorMessage.Should().Be(SpaRequestsViewModel.NotSignedInMessage);
    }

    [Fact]
    public async Task Paging_moves_between_server_pages()
    {
        for (var i = 1; i <= SpaRequestsViewModel.PageSize + 5; i++)
        {
            Store.AddPending(i, Day.AddDays(i), new TimeOnly(10, 0));
        }

        await _viewModel.LoadAsync(1);

        _viewModel.TotalPages.Should().Be(2);
        _viewModel.PageLabel.Should().Be("Page 1 sur 2");
        _viewModel.PreviousPageCommand.CanExecute(null).Should().BeFalse();
        _viewModel.NextPageCommand.CanExecute(null).Should().BeTrue();

        await _viewModel.NextPageCommand.ExecuteAsync();

        _viewModel.Page.Should().Be(2);
        _viewModel.Requests.Select(r => r.Id).Should().Equal(21, 22, 23, 24, 25);
        _viewModel.NextPageCommand.CanExecute(null).Should().BeFalse();
        _viewModel.PreviousPageCommand.CanExecute(null).Should().BeTrue();
        Store.PageRequests.Last().Should().Be((2, SpaRequestsViewModel.PageSize));
    }

    [Fact]
    public async Task Deciding_the_last_request_of_the_last_page_goes_back_to_the_previous_page()
    {
        for (var i = 1; i <= SpaRequestsViewModel.PageSize + 1; i++)
        {
            Store.AddPending(i, Day.AddDays(i), new TimeOnly(10, 0));
        }

        await _viewModel.LoadAsync(2);
        _viewModel.SelectedRequest = _viewModel.Requests.Single();

        await _viewModel.ConfirmCommand.ExecuteAsync();

        _viewModel.Page.Should().Be(1);
        _viewModel.TotalPages.Should().Be(1);
        _viewModel.Requests.Should().HaveCount(SpaRequestsViewModel.PageSize);
        _viewModel.StatusMessage.Should().NotBeNull("le message de confirmation reste affiché après le rechargement");
    }

    [Fact]
    public async Task Refresh_clears_previous_messages()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0));
        await LoadAndSelectAsync(1);
        await _viewModel.ConfirmCommand.ExecuteAsync();

        await _viewModel.RefreshCommand.ExecuteAsync();

        _viewModel.StatusMessage.Should().BeNull();
        _viewModel.ErrorMessage.Should().BeNull();
    }

    [Fact]
    public async Task Logs_never_contain_customer_names_notes_or_reasons()
    {
        Store.AddPending(1, Day, new TimeOnly(10, 0), customerName: "Alice Durand", notes: "Allergie aux huiles");
        Store.AddPending(2, Day, new TimeOnly(11, 0), customerName: "Bruno Petit", notes: "Femme enceinte");
        await LoadAndSelectAsync(1);
        Store.NextError = SpaRequestDecisionError.StaffNotAllowed;
        _viewModel.DeclineReason = "Praticienne absente";
        await _viewModel.DeclineCommand.ExecuteAsync();
        Store.NextError = null;
        Store.ThrowOnDecision = new InvalidOperationException("panne");
        await _viewModel.DeclineCommand.ExecuteAsync();

        _logger.Entries.Should().NotBeEmpty();
        _logger.AllText.Should().Contain("SpaBookingRequestId=1").And.Contain($"UserId={StaffUserId}");
        foreach (var forbidden in new[] { "Alice", "Durand", "Bruno", "Petit", "Allergie", "enceinte", "Praticienne", "Camille" })
        {
            _logger.AllText.Should().NotContain(forbidden);
        }
    }
}
