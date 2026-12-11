using FluentAssertions;
using HotelBooking.Application.Alerts;
using HotelBooking.Application.Payments;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.ViewModels;

namespace HotelBooking.Wpf.Tests;

public sealed class PaymentsViewModelTests : IDisposable
{
    private static readonly DateOnly CheckIn = new(2044, 6, 20);

    private readonly TestHost _host = new();

    public void Dispose() => _host.Dispose();

    private PaymentsViewModel CreateViewModel()
        => new(_host.ScopeFactory, _host.Session, new RecordingLogger<PaymentsViewModel>());

    private OpenReservationDto AddStay(decimal total = 200m, decimal paid = 0m)
        => _host.Payments.AddOpenReservation("HB-2044-0001", "Alice Durand", "201", CheckIn, CheckIn.AddDays(2), total, paid);

    [Fact]
    public async Task An_admin_sees_the_alerts_and_the_open_reservations()
    {
        _host.SignInAdmin();
        _host.Payments.AddAlert(new OperationalAlertDto(
            AlertType.ArrivalToday, AlertSeverity.Info, "Arrivée aujourd'hui, chambre 201.", 1, "HB-2044-0001", null));
        AddStay();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.Alerts.Should().ContainSingle();
        vm.OpenReservations.Should().ContainSingle();
        vm.OpenCountLabel.Should().Be("1 réservation en cours ou à venir");
    }

    [Fact]
    public async Task An_employee_sees_the_access_message_and_no_payment_data()
    {
        _host.SignInEmployee();
        AddStay();
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.ShowAccessDenied.Should().BeTrue();
        vm.AccessMessage.Should().Be(PaymentsViewModel.NotAdminMessage);
        vm.OpenReservations.Should().BeEmpty();
        _host.Payments.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Selecting_a_reservation_shows_its_balance_and_payments()
    {
        _host.SignInAdmin();
        AddStay(total: 200m, paid: 50m);
        var vm = CreateViewModel();
        await vm.LoadAsync();

        vm.SelectedReservation = vm.OpenReservations.Single();
        await vm.PaymentsLoading;

        vm.BalanceLabel.Should().Be("Solde restant : 150,00 €");
        vm.Payments.Should().ContainSingle().Which.Amount.Should().Be("50,00 €");
    }

    [Fact]
    public async Task Recording_a_payment_updates_the_balance_and_clears_the_form()
    {
        _host.SignInAdmin();
        var stay = AddStay();
        var vm = CreateViewModel();
        await vm.LoadAsync();
        vm.SelectedReservation = vm.OpenReservations.Single();
        await vm.PaymentsLoading;
        vm.AmountText = "120,50";
        vm.ReferenceText = "  CB-1  ";
        vm.RecordPaymentCommand.CanExecute(null).Should().BeTrue();

        await vm.RecordPaymentCommand.ExecuteAsync();
        await vm.PaymentsLoading;

        _host.Payments.PaymentsOf(stay.Id).Should().ContainSingle(p => p.Amount == 120.50m && p.Reference == "CB-1");
        vm.BalanceLabel.Should().Be("Solde restant : 79,50 €");
        vm.Payments.Should().ContainSingle(p => p.Reference == "CB-1");
        vm.AmountText.Should().BeEmpty();
        vm.StatusMessage.Should().Contain("120,50 €");
    }

    [Fact]
    public async Task An_amount_above_the_balance_cannot_be_recorded()
    {
        _host.SignInAdmin();
        AddStay(total: 200m);
        var vm = CreateViewModel();
        await vm.LoadAsync();
        vm.SelectedReservation = vm.OpenReservations.Single();
        await vm.PaymentsLoading;

        vm.AmountText = "200,01";

        vm.AmountError.Should().Be(PaymentsViewModel.AmountExceedsBalanceMessage);
        vm.RecordPaymentCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task A_text_that_is_not_an_amount_cannot_be_recorded()
    {
        _host.SignInAdmin();
        AddStay();
        var vm = CreateViewModel();
        await vm.LoadAsync();
        vm.SelectedReservation = vm.OpenReservations.Single();
        await vm.PaymentsLoading;

        vm.AmountText = "abc";

        vm.AmountError.Should().Be(PaymentsViewModel.InvalidAmountMessage);
        vm.RecordPaymentCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task A_refusal_from_the_service_is_shown_to_the_user()
    {
        _host.SignInAdmin();
        AddStay();
        var vm = CreateViewModel();
        await vm.LoadAsync();
        vm.SelectedReservation = vm.OpenReservations.Single();
        await vm.PaymentsLoading;
        vm.AmountText = "10";
        _host.Payments.NextError = PaymentError.ReservationCancelled;

        await vm.RecordPaymentCommand.ExecuteAsync();

        vm.ErrorMessage.Should().Be(PaymentsViewModel.CancelledMessage);
    }

    [Fact]
    public async Task A_technical_failure_shows_a_generic_message()
    {
        _host.SignInAdmin();
        AddStay();
        var vm = CreateViewModel();
        await vm.LoadAsync();
        vm.SelectedReservation = vm.OpenReservations.Single();
        await vm.PaymentsLoading;
        vm.AmountText = "10";
        _host.Payments.ThrowOnRecord = new InvalidOperationException("panne simulée");

        await vm.RecordPaymentCommand.ExecuteAsync();

        vm.ErrorMessage.Should().Be(PaymentsViewModel.OperationErrorMessage);
    }

    [Fact]
    public async Task A_loading_failure_shows_the_load_message()
    {
        _host.SignInAdmin();
        _host.Payments.ThrowOnLoad = new InvalidOperationException("panne simulée");
        var vm = CreateViewModel();

        await vm.LoadAsync();

        vm.ErrorMessage.Should().Be(PaymentsViewModel.LoadErrorMessage);
    }

    [Fact]
    public void An_employee_cannot_record_a_payment()
    {
        _host.SignInEmployee();
        var vm = CreateViewModel();
        vm.AmountText = "10";

        vm.RecordPaymentCommand.CanExecute(null).Should().BeFalse();
    }
}
