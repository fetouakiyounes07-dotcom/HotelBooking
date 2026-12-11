using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Accounts;
using HotelBooking.Application.Common;
using HotelBooking.Application.Spa;
using HotelBooking.Domain.Enums;
using HotelBooking.Wpf.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace HotelBooking.Wpf.Tests;

/// <summary>Comptes en mémoire : e-mail, mot de passe et compte renvoyé en cas de succès.</summary>
public sealed class FakeUserAccountService : IUserAccountService
{
    private readonly Dictionary<string, (string Password, UserDto User)> _accounts = new(StringComparer.OrdinalIgnoreCase);

    public Exception? ThrowOnVerify { get; set; }
    public int VerifyCalls { get; private set; }

    public UserDto Add(string email, string password, UserRole role, int id, string firstName = "Camille", string lastName = "Martin")
    {
        var user = new UserDto(id, email, firstName, lastName, role, true, DateTime.UtcNow);
        _accounts[email] = (password, user);
        return user;
    }

    public Task<CreateUserResult> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<VerifyPasswordResult> VerifyPasswordAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        VerifyCalls++;
        if (ThrowOnVerify is not null)
        {
            throw ThrowOnVerify;
        }

        return Task.FromResult(_accounts.TryGetValue(email.Trim(), out var account) && account.Password == password
            ? VerifyPasswordResult.Success(account.User)
            : VerifyPasswordResult.Failed());
    }
}

/// <summary>
/// Demandes en attente en mémoire, triées comme en base (date, heure, identifiant), et décisions du personnel.
/// Une décision réussie retire la demande de la liste des demandes en attente.
/// </summary>
public sealed class FakeSpaBackOffice : ISpaBookingRequestRepository, ISpaRequestDecisionService
{
    private readonly List<PendingSpaRequestDto> _pending = new();

    public List<(int Page, int PageSize)> PageRequests { get; } = new();
    public List<(string Kind, int RequestId, int StaffUserId, string? Reason)> Decisions { get; } = new();

    public SpaRequestDecisionError? NextError { get; set; }
    public Exception? ThrowOnDecision { get; set; }
    public Exception? ThrowOnLoad { get; set; }

    public PendingSpaRequestDto AddPending(
        int id, DateOnly date, TimeOnly time, string customerName = "Alice Durand", string? notes = "Pression douce")
    {
        var dto = new PendingSpaRequestDto(id, date, time, 100 + id, customerName, "Massage", 60, notes);
        _pending.Add(dto);
        return dto;
    }

    /// <summary>Retire une demande sans passer par le ViewModel (décidée par un collègue, annulée par le client).</summary>
    public void RemovePending(int id) => _pending.RemoveAll(r => r.Id == id);

    public Task<PagedResult<PendingSpaRequestDto>> GetPendingAsync(int page, int pageSize, CancellationToken cancellationToken = default)
    {
        PageRequests.Add((page, pageSize));
        if (ThrowOnLoad is not null)
        {
            throw ThrowOnLoad;
        }

        var sorted = _pending.OrderBy(r => r.RequestedDate).ThenBy(r => r.RequestedTime).ThenBy(r => r.Id).ToList();
        var items = sorted.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        return Task.FromResult(new PagedResult<PendingSpaRequestDto>(items, page, pageSize, sorted.Count));
    }

    public Task<SpaRequestDecisionResult> ConfirmAsync(int requestId, int staffUserId, CancellationToken cancellationToken = default)
        => DecideAsync("confirm", requestId, staffUserId, null, SpaRequestStatus.Confirmed);

    public Task<SpaRequestDecisionResult> DeclineAsync(int requestId, int staffUserId, string? reason = null, CancellationToken cancellationToken = default)
        => DecideAsync("decline", requestId, staffUserId, reason, SpaRequestStatus.Declined);

    private Task<SpaRequestDecisionResult> DecideAsync(string kind, int requestId, int staffUserId, string? reason, SpaRequestStatus target)
    {
        Decisions.Add((kind, requestId, staffUserId, reason));
        if (ThrowOnDecision is not null)
        {
            throw ThrowOnDecision;
        }

        if (NextError is { } error)
        {
            return Task.FromResult(SpaRequestDecisionResult.Failure(error));
        }

        if (_pending.RemoveAll(r => r.Id == requestId) == 0)
        {
            return Task.FromResult(SpaRequestDecisionResult.Failure(SpaRequestDecisionError.TransitionNotAllowed));
        }

        return Task.FromResult(SpaRequestDecisionResult.Success(target, DateTime.UtcNow));
    }

    public Task<CreateSpaBookingRequestResult> CreateAsync(CreateSpaBookingRequest request, DateOnly today, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();

    public Task<PagedResult<SpaBookingRequestDto>> GetByCustomerAsync(int customerId, int page, int pageSize, CancellationToken cancellationToken = default)
        => throw new NotSupportedException();
}

/// <summary>Journal en mémoire : messages formatés et valeurs des propriétés structurées.</summary>
public sealed class RecordingLogger<T> : ILogger<T>
{
    public List<string> Entries { get; } = new();

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        var values = state is IEnumerable<KeyValuePair<string, object?>> pairs
            ? string.Join(" | ", pairs.Select(p => $"{p.Key}={p.Value}"))
            : string.Empty;
        Entries.Add($"{logLevel}: {formatter(state, exception)} [{values}]");
    }

    /// <summary>Texte complet du journal, pour vérifier qu'aucune donnée personnelle n'y figure.</summary>
    public string AllText => string.Join(Environment.NewLine, Entries);
}

/// <summary>Conteneur DI de test : les ViewModels résolvent leurs services dans une portée, comme dans l'application.</summary>
public sealed class TestHost : IDisposable
{
    public TestHost()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IUserAccountService>(Accounts);
        services.AddSingleton<ISpaBookingRequestRepository>(SpaBackOffice);
        services.AddSingleton<ISpaRequestDecisionService>(SpaBackOffice);
        services.AddSingleton<HotelBooking.Application.Abstractions.IRestaurantTableManagement>(RestaurantTables);
        services.AddSingleton<ICustomerBackOffice>(Customers);
        services.AddSingleton<HotelBooking.Application.Abstractions.IRoomTypeManagement>(RoomTypes);
        services.AddSingleton<HotelBooking.Application.Abstractions.IRoomAvailabilityManagement>(RoomAvailability);
        services.AddSingleton<HotelBooking.Application.Abstractions.IPaymentManagement>(Payments);
        services.AddSingleton<HotelBooking.Application.Abstractions.IOperationalAlerts>(Payments);
        services.AddSingleton<HotelBooking.Application.Abstractions.IDashboardQueries>(Dashboard);
        services.AddSingleton<HotelBooking.Application.Abstractions.IStaffManagement>(Staff);
        services.AddSingleton<HotelBooking.Wpf.Dialogs.IFileOpenDialog>(FileOpenDialog);
        services.AddSingleton<HotelBooking.Application.Abstractions.IRoomImportService>(RoomImports);
        services.AddSingleton<IReservationBackOffice>(Reservations);
        services.AddSingleton<IReservationVoucherService>(Vouchers);
        services.AddSingleton<HotelBooking.Wpf.Dialogs.IVoucherFileDialog>(FileDialog);
        services.AddSingleton<HotelBooking.Application.Abstractions.IReservationExportService>(Exports);
        services.AddSingleton<HotelBooking.Wpf.Dialogs.IFileSaveDialog>(SaveDialog);
        Provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    public FakeUserAccountService Accounts { get; } = new();
    public FakeSpaBackOffice SpaBackOffice { get; } = new();
    public FakeRestaurantTables RestaurantTables { get; } = new();
    public FakeCustomers Customers { get; } = new();
    public FakeRoomTypes RoomTypes { get; } = new();
    public FakeRoomAvailability RoomAvailability { get; } = new();
    public FakePayments Payments { get; } = new();
    public FakeDashboardQueries Dashboard { get; } = new();
    public FakeStaffManagement Staff { get; } = new();
    public FakeFileOpenDialog FileOpenDialog { get; } = new();
    public FakeRoomImportService RoomImports { get; } = new();
    public FakeReservationBackOffice Reservations { get; } = new();
    public FakeReservationVouchers Vouchers { get; } = new();
    public FakeVoucherFileDialog FileDialog { get; } = new();
    public FakeReservationExports Exports { get; } = new();
    public FakeFileSaveDialog SaveDialog { get; } = new();
    public StaffSession Session { get; } = new();
    public ServiceProvider Provider { get; }
    public IServiceScopeFactory ScopeFactory => Provider.GetRequiredService<IServiceScopeFactory>();

    public void SignInEmployee(int userId = 7)
        => Session.SignIn(new StaffUser(userId, "Camille Martin", UserRole.Employee));

    public void SignInAdmin(int userId = 1)
        => Session.SignIn(new StaffUser(userId, "Camille Martin", UserRole.Admin));

    public void Dispose() => Provider.Dispose();
}
