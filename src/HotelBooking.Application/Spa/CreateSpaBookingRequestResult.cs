using System.Diagnostics.CodeAnalysis;

namespace HotelBooking.Application.Spa;

public sealed class CreateSpaBookingRequestResult
{
    private CreateSpaBookingRequestResult(SpaBookingRequestDto? request, SpaBookingRequestError? error)
    {
        Request = request;
        Error = error;
    }

    /// <summary>Demande enregistrée. Null en cas d'échec.</summary>
    public SpaBookingRequestDto? Request { get; }

    /// <summary>Motif du refus. Null en cas de succès.</summary>
    public SpaBookingRequestError? Error { get; }

    [MemberNotNullWhen(true, nameof(Request))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => Request is not null;

    public static CreateSpaBookingRequestResult Success(SpaBookingRequestDto request)
        => new(request ?? throw new ArgumentNullException(nameof(request)), null);

    public static CreateSpaBookingRequestResult Failure(SpaBookingRequestError error) => new(null, error);
}
