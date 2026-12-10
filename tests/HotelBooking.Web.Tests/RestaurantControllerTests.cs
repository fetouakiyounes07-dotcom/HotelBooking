using System.Security.Claims;
using FluentAssertions;
using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Common;
using HotelBooking.Application.Email;
using HotelBooking.Application.Restaurant;
using HotelBooking.Domain.Enums;
using HotelBooking.Web.Controllers;
using HotelBooking.Web.Models.Restaurant;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Web.Tests;

/// <summary>
/// Comportement du contrôleur du restaurant avec des doublures écrites à la main (aucun package de simulation).
/// Heure de l'hôtel figée au 10 juin 2026, 10:00 (fuseau UTC pour les tests).
/// </summary>
public sealed class RestaurantControllerTests
{
    private const int UserId = 7;
    private const int CustomerId = 42;
    private const string Phone = "+212 6 12 34 56 78";
    private const string Notes = "Allergie aux arachides";

    private static readonly DateOnly Today = new(2026, 6, 10);

    private readonly FakeBookingService _bookings = new();
    private readonly FakeAvailabilityService _availability = new();
    private readonly FakeCustomerDirectory _customers = new();
    private readonly FakeEmailQueue _emails = new();
    private readonly CapturingLogger<RestaurantController> _logger = new();

    [Fact]
    public async Task Index_shows_the_phone_of_the_customer_record()
    {
        var result = await CreateController().Index(CancellationToken.None);

        var model = result.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<RestaurantBookingViewModel>().Subject;
        model.ContactPhone.Should().Be(Phone);
        model.Today.Should().Be(Today);
        model.MaxPartySize.Should().Be(8);
    }

    [Theory]
    [InlineData(9)]
    [InlineData(0)]
    public async Task Party_outside_1_to_largest_active_table_is_refused_by_the_form(int partySize)
    {
        var form = ValidForm();
        form.PartySize = partySize;
        var controller = CreateController();

        var result = await controller.Book(form, CancellationToken.None);

        result.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be(nameof(RestaurantController.Index));
        controller.ModelState["PartySize"]!.Errors.Select(e => e.ErrorMessage).Should().Equal(
            "Le nombre de personnes doit être compris entre 1 et 8. Pour un groupe plus nombreux, contactez l'hôtel.");
        _bookings.BookCalls.Should().Be(0);
    }

    [Fact]
    public async Task Party_equal_to_the_largest_active_table_reaches_the_service()
    {
        var form = ValidForm();
        form.PartySize = 8;

        var result = await CreateController().Book(form, CancellationToken.None);

        result.Should().BeOfType<RedirectToActionResult>();
        _bookings.LastRequest!.PartySize.Should().Be(8);
    }

    [Fact]
    public async Task Without_any_active_table_the_service_refusal_is_shown()
    {
        _availability.LargestCapacity = null;
        _bookings.NextBookResult = CreateRestaurantBookingResult.Failure(RestaurantBookingError.NoTableLargeEnough);
        var controller = CreateController();

        await controller.Book(ValidForm(), CancellationToken.None);

        controller.ModelState[string.Empty]!.Errors.Select(e => e.ErrorMessage).Should().Equal(
            "Aucune de nos tables ne peut accueillir un groupe de cette taille. Contactez l'hôtel : nous chercherons une solution avec vous.");
    }

    [Fact]
    public async Task Account_without_customer_record_gets_the_dedicated_page()
    {
        _customers.CustomerId = null;

        var result = await CreateController().Index(CancellationToken.None);

        result.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be("NoCustomerProfile");
        _bookings.BookCalls.Should().Be(0);
    }

    [Fact]
    public async Task Successful_booking_redirects_to_the_confirmation_and_queues_the_email()
    {
        var controller = CreateController();

        var result = await controller.Book(ValidForm(), CancellationToken.None);

        var redirect = result.Should().BeOfType<RedirectToActionResult>().Subject;
        redirect.ActionName.Should().Be(nameof(RestaurantController.Confirmation));
        redirect.RouteValues!["reference"].Should().Be("RB-2026-0001");
        _emails.Jobs.Should().Equal(EmailJob.RestaurantBookingConfirmed(501));
        _bookings.LastRequest.Should().Be(new CreateRestaurantBookingRequest(
            CustomerId, Today.AddDays(1), new TimeOnly(20, 0), 4, Notes));
    }

    [Fact]
    public async Task Slot_in_the_past_is_refused_before_calling_the_service()
    {
        var form = ValidForm();
        form.Date = Today;
        form.StartTime = new TimeOnly(12, 30);
        var controller = CreateController(now: new TimeOnly(13, 0));

        var result = await controller.Book(form, CancellationToken.None);

        result.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be(nameof(RestaurantController.Index));
        controller.ModelState["StartTime"]!.Errors.Select(e => e.ErrorMessage).Should().Equal(
            "Ce créneau est déjà passé. Choisissez une heure plus tardive ou un autre jour.");
        _bookings.BookCalls.Should().Be(0);
    }

    [Fact]
    public async Task Refusal_from_the_service_is_shown_with_its_exact_text()
    {
        _bookings.NextBookResult = CreateRestaurantBookingResult.Failure(RestaurantBookingError.NoTableAvailable);
        var controller = CreateController();

        var result = await controller.Book(ValidForm(), CancellationToken.None);

        result.Should().BeOfType<ViewResult>();
        controller.ModelState[string.Empty]!.Errors.Select(e => e.ErrorMessage).Should().Equal(
            "Toutes les tables sont prises sur ce créneau. Choisissez une autre heure ou un autre jour.");
        _emails.Jobs.Should().BeEmpty();
    }

    [Fact]
    public async Task Lock_timeout_shows_the_busy_message()
    {
        _bookings.ThrowLockTimeout = true;
        var controller = CreateController();

        await controller.Book(ValidForm(), CancellationToken.None);

        controller.ModelState[string.Empty]!.Errors.Select(e => e.ErrorMessage)
            .Should().Equal(RestaurantMessages.Busy);
    }

    [Fact]
    public async Task Confirmation_of_another_customers_booking_is_not_found()
    {
        _bookings.Stored = Booking(customerId: CustomerId + 1);

        var result = await CreateController().Confirmation("RB-2026-0001", CancellationToken.None);

        result.Should().BeOfType<ViewResult>().Which.ViewName.Should().Be("NotFound");
    }

    [Fact]
    public async Task Confirmation_of_own_booking_offers_cancellation_before_the_deadline()
    {
        _bookings.Stored = Booking();

        var result = await CreateController().Confirmation("RB-2026-0001", CancellationToken.None);

        var model = result.Should().BeOfType<ViewResult>().Which.Model.Should().BeOfType<RestaurantConfirmationViewModel>().Subject;
        model.CanCancel.Should().BeTrue();
    }

    [Fact]
    public async Task Cancellation_after_the_deadline_redirects_with_the_exact_message()
    {
        _bookings.NextCancelResult = CancelRestaurantBookingResult.Failure(CancelRestaurantBookingError.DeadlinePassed);
        var controller = CreateController();

        var result = await controller.Cancel(501, CancellationToken.None);

        result.Should().BeOfType<RedirectToActionResult>().Which.ActionName.Should().Be(nameof(RestaurantController.MyBookings));
        controller.TempData.Values.Should().Contain(
            "Il est trop tard pour annuler en ligne : l'annulation se fait au plus tard 2 heures avant l'heure prévue. Appelez l'hôtel.");
        _emails.Jobs.Should().BeEmpty();
    }

    [Fact]
    public async Task Successful_cancellation_uses_the_connected_customer_and_queues_the_email()
    {
        var controller = CreateController();

        await controller.Cancel(501, CancellationToken.None);

        _bookings.LastCancel.Should().Be((501, CustomerId));
        _emails.Jobs.Should().Equal(EmailJob.RestaurantBookingCancelled(501));
        controller.TempData.Values.Should().Contain(RestaurantMessages.Cancelled);
    }

    [Fact]
    public async Task Logs_hold_only_identifiers_reference_and_reason()
    {
        // Un contrôleur neuf par requête, comme en production (ModelState n'est pas partagé).
        await CreateController().Index(CancellationToken.None);
        await CreateController().Book(ValidForm(), CancellationToken.None);
        await CreateController().Cancel(501, CancellationToken.None);
        _bookings.NextBookResult = CreateRestaurantBookingResult.Failure(RestaurantBookingError.NoTableAvailable);
        _bookings.NextCancelResult = CancelRestaurantBookingResult.Failure(CancelRestaurantBookingError.DeadlinePassed);
        await CreateController().Book(ValidForm(), CancellationToken.None);
        await CreateController().Cancel(501, CancellationToken.None);
        _bookings.ThrowLockTimeout = true;
        await CreateController().Book(ValidForm(), CancellationToken.None);
        await CreateController().Cancel(501, CancellationToken.None);
        _bookings.ThrowLockTimeout = false;
        _bookings.NextBookResult = null;
        _bookings.NextCancelResult = null;
        _emails.Accept = false;
        await CreateController().Book(ValidForm(), CancellationToken.None);
        await CreateController().Cancel(501, CancellationToken.None);
        _customers.CustomerId = null;
        await CreateController().Index(CancellationToken.None);

        _logger.Entries.Should().HaveCount(11);
        foreach (var entry in _logger.Entries)
        {
            entry.Properties.Select(p => p.Key)
                .Should().BeSubsetOf(new[] { "CustomerId", "BookingId", "Reference", "Reason", "{OriginalFormat}" });
            entry.Message.Should().NotContain(Phone).And.NotContain(Notes).And.NotContain("@");
        }
    }

    private static RestaurantBookingViewModel ValidForm() => new()
    {
        Date = Today.AddDays(1),
        StartTime = new TimeOnly(20, 0),
        PartySize = 4,
        Notes = Notes
    };

    private static RestaurantBookingDto Booking(int customerId = CustomerId) => new(
        501, "RB-2026-0001", customerId, 3, "Table 3", Today.AddDays(1), new TimeOnly(20, 0), 4, Notes,
        RestaurantBookingStatus.Confirmed, new DateTime(2026, 6, 10, 8, 0, 0, DateTimeKind.Utc), null);

    private RestaurantController CreateController(TimeOnly? now = null)
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, UserId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                    new Claim(ClaimTypes.Role, nameof(UserRole.Customer))
                },
                "Test"))
        };

        var clock = new FixedTimeProvider(Today.ToDateTime(now ?? new TimeOnly(10, 0)));
        return new RestaurantController(_bookings, _availability, _customers, _emails, clock, _logger)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new MemoryTempDataProvider())
        };
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now;

        public FixedTimeProvider(DateTime local) => _now = new DateTimeOffset(local, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private sealed class MemoryTempDataProvider : ITempDataProvider
    {
        private IDictionary<string, object> _values = new Dictionary<string, object>();

        public IDictionary<string, object> LoadTempData(HttpContext context) => _values;

        public void SaveTempData(HttpContext context, IDictionary<string, object> values) => _values = values;
    }

    private sealed class FakeCustomerDirectory : ICustomerDirectory
    {
        public int? CustomerId { get; set; } = RestaurantControllerTests.CustomerId;

        public Task<int?> GetCustomerIdByUserIdAsync(int userId, CancellationToken cancellationToken = default)
            => Task.FromResult(userId == UserId ? CustomerId : null);

        public Task<string?> GetPhoneAsync(int customerId, CancellationToken cancellationToken = default)
            => Task.FromResult<string?>(customerId == RestaurantControllerTests.CustomerId ? Phone : null);
    }

    /// <summary>Plus grande table active : 8 couverts, comme T6 dans le seed.</summary>
    private sealed class FakeAvailabilityService : IRestaurantAvailabilityService
    {
        public int? LargestCapacity { get; set; } = 8;

        public Task<int?> GetLargestActiveTableCapacityAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(LargestCapacity);

        public Task<RestaurantAvailabilityResult> GetAvailableTablesAsync(
            RestaurantAvailabilityQuery query, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<bool> IsTableAvailableAsync(
            int tableId, DateOnly date, TimeOnly start, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private sealed class FakeEmailQueue : IEmailQueue
    {
        public bool Accept { get; set; } = true;
        public List<EmailJob> Jobs { get; } = new();

        public bool TryEnqueue(EmailJob job)
        {
            if (Accept)
            {
                Jobs.Add(job);
            }

            return Accept;
        }
    }

    private sealed class FakeBookingService : IRestaurantBookingService
    {
        public int BookCalls { get; private set; }
        public CreateRestaurantBookingRequest? LastRequest { get; private set; }
        public (int BookingId, int CustomerId)? LastCancel { get; private set; }
        public CreateRestaurantBookingResult? NextBookResult { get; set; }
        public CancelRestaurantBookingResult? NextCancelResult { get; set; }
        public bool ThrowLockTimeout { get; set; }
        public RestaurantBookingDto? Stored { get; set; }

        public Task<CreateRestaurantBookingResult> BookAsync(
            CreateRestaurantBookingRequest request, CancellationToken cancellationToken = default)
        {
            BookCalls++;
            LastRequest = request;
            if (ThrowLockTimeout)
            {
                throw new RestaurantBookingLockTimeoutException(5000);
            }

            return Task.FromResult(NextBookResult ?? CreateRestaurantBookingResult.Success(Booking(request.CustomerId)));
        }

        public Task<CancelRestaurantBookingResult> CancelAsync(
            int bookingId, int customerId, CancellationToken cancellationToken = default)
        {
            LastCancel = (bookingId, customerId);
            if (ThrowLockTimeout)
            {
                throw new RestaurantBookingLockTimeoutException(5000);
            }

            return Task.FromResult(NextCancelResult ?? CancelRestaurantBookingResult.Success(DateTime.UtcNow));
        }

        public Task<RestaurantBookingDto?> GetByReferenceAsync(string reference, CancellationToken cancellationToken = default)
            => Task.FromResult(Stored?.Reference == reference ? Stored : null);

        public Task<PagedResult<RestaurantBookingDto>> GetByCustomerAsync(
            int customerId, int page, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(PagedResult<RestaurantBookingDto>.Empty(page, pageSize));
    }

    private sealed record LogEntry(LogLevel Level, string Message, IReadOnlyList<KeyValuePair<string, object?>> Properties);

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<LogEntry> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            var properties = state as IReadOnlyList<KeyValuePair<string, object?>> ?? Array.Empty<KeyValuePair<string, object?>>();
            Entries.Add(new LogEntry(logLevel, formatter(state, exception), properties));
        }
    }
}
