using FluentAssertions;
using HotelBooking.Application.Restaurant;
using HotelBooking.Web.Models.Restaurant;

namespace HotelBooking.Web.Tests;

public sealed class RestaurantMessagesTests
{
    [Theory]
    [InlineData(RestaurantBookingError.InvalidSlot, "StartTime",
        "Choisissez l'une des heures proposées, entre 12:00 et 21:00.")]
    [InlineData(RestaurantBookingError.SlotInPast, "StartTime",
        "Ce créneau est déjà passé. Choisissez une heure plus tardive ou un autre jour.")]
    [InlineData(RestaurantBookingError.InvalidPartySize, "PartySize",
        "Il faut au moins une personne.")]
    [InlineData(RestaurantBookingError.InvalidNotes, "Notes",
        "Les précisions ne doivent pas dépasser 500 caractères.")]
    [InlineData(RestaurantBookingError.CustomerNotFound, "",
        "Votre fiche client est introuvable. Contactez la réception pour finaliser votre réservation.")]
    [InlineData(RestaurantBookingError.NoTableLargeEnough, "",
        "Aucune de nos tables ne peut accueillir un groupe de cette taille. Contactez l'hôtel : nous chercherons une solution avec vous.")]
    [InlineData(RestaurantBookingError.NoTableAvailable, "",
        "Toutes les tables sont prises sur ce créneau. Choisissez une autre heure ou un autre jour.")]
    public void Booking_errors_have_exact_texts(RestaurantBookingError error, string field, string message)
        => RestaurantMessages.ForBooking(error).Should().Be((field, message));

    [Theory]
    [InlineData(RestaurantBookingError.TableNotFound)]
    [InlineData(RestaurantBookingError.TableInactive)]
    [InlineData(RestaurantBookingError.CapacityExceeded)]
    [InlineData(RestaurantBookingError.TableUnavailable)]
    public void Back_office_table_errors_get_the_generic_message(RestaurantBookingError error)
        => RestaurantMessages.ForBooking(error)
            .Should().Be((string.Empty, "La réservation n'a pas pu être enregistrée."));

    [Theory]
    [InlineData(CancelRestaurantBookingError.NotFound, "Cette réservation est introuvable.")]
    [InlineData(CancelRestaurantBookingError.NotCancellable, "Cette réservation est déjà annulée.")]
    [InlineData(CancelRestaurantBookingError.DeadlinePassed,
        "Il est trop tard pour annuler en ligne : l'annulation se fait au plus tard 2 heures avant l'heure prévue. Appelez l'hôtel.")]
    public void Cancellation_errors_have_exact_texts(CancelRestaurantBookingError error, string message)
        => RestaurantMessages.ForCancellation(error).Should().Be(message);

    [Fact]
    public void Form_limit_and_no_table_large_enough_both_send_the_guest_to_the_hotel()
    {
        // Même consigne des deux côtés : le formulaire refuse au-delà de la plus grande table active,
        // et le service refuse (NoTableLargeEnough) si les tables changent entre l'affichage et l'envoi.
        RestaurantMessages.PartySizeOutOfRange(8).Should().EndWith("contactez l'hôtel.");
        RestaurantMessages.ForBooking(RestaurantBookingError.NoTableLargeEnough).Message
            .Should().Contain("Contactez l'hôtel");
    }

    [Fact]
    public void Every_cancellation_error_has_its_own_message()
        => Enum.GetValues<CancelRestaurantBookingError>()
            .Select(RestaurantMessages.ForCancellation)
            .Should().OnlyHaveUniqueItems()
            .And.NotContain("L'annulation n'a pas pu être enregistrée.");

    [Fact]
    public void Validation_templates_have_exact_texts()
    {
        RestaurantMessages.DateRequired.Should().Be("Choisissez une date.");
        RestaurantMessages.StartTimeRequired.Should().Be("Choisissez une heure.");
        RestaurantMessages.PartySizeRequired.Should().Be("Indiquez le nombre de personnes.");
        RestaurantMessages.PartySizeOutOfRange(8).Should().Be(
            "Le nombre de personnes doit être compris entre 1 et 8. Pour un groupe plus nombreux, contactez l'hôtel.");
        RestaurantMessages.NotesTooLong.Should().Be("Les précisions ne doivent pas dépasser {1} caractères.");
        RestaurantMessages.Busy.Should().Be("Le service de réservation est momentanément occupé. Réessayez dans un instant.");
    }
}
