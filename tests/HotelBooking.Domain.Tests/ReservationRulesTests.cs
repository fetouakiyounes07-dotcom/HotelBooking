using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class ReservationRulesTests
{
    private static DateOnly D(int day) => new(2026, 1, day);

    private static bool ReservationOverlaps(int resIn, int resOut, int start, int end)
        => ReservationRules.OverlapsStay(D(start), D(end)).Compile()(
            new Reservation { CheckIn = D(resIn), CheckOut = D(resOut) });

    private static bool BlockOverlaps(int blockStart, int blockEnd, int start, int end)
        => ReservationRules.BlockOverlapsStay(D(start), D(end)).Compile()(
            new RoomBlock { StartDate = D(blockStart), EndDate = D(blockEnd) });

    // Existant [10, 15)
    [Theory]
    [InlineData(8, 12)]   // chevauchement partiel au début
    [InlineData(13, 18)]  // chevauchement partiel à la fin
    [InlineData(11, 13)]  // séjour inclus
    [InlineData(5, 20)]   // séjour englobant
    [InlineData(10, 15)]  // dates identiques
    public void OverlapsStay_returns_true_when_dates_overlap(int start, int end)
        => ReservationOverlaps(10, 15, start, end).Should().BeTrue();

    [Theory]
    [InlineData(15, 18)]  // arrivée le jour du départ existant
    [InlineData(7, 10)]   // départ le jour de l'arrivée existante
    [InlineData(1, 5)]    // complètement avant
    [InlineData(20, 25)]  // complètement après
    public void OverlapsStay_returns_false_when_adjacent_or_disjoint(int start, int end)
        => ReservationOverlaps(10, 15, start, end).Should().BeFalse();

    [Theory]
    [InlineData(8, 12)]
    [InlineData(13, 18)]
    [InlineData(11, 13)]
    [InlineData(5, 20)]
    [InlineData(10, 15)]
    public void BlockOverlapsStay_returns_true_when_dates_overlap(int start, int end)
        => BlockOverlaps(10, 15, start, end).Should().BeTrue();

    [Theory]
    [InlineData(15, 18)]
    [InlineData(7, 10)]
    [InlineData(1, 5)]
    [InlineData(20, 25)]
    public void BlockOverlapsStay_returns_false_when_adjacent_or_disjoint(int start, int end)
        => BlockOverlaps(10, 15, start, end).Should().BeFalse();

    [Theory]
    [InlineData(10, 11, 1)]
    [InlineData(10, 15, 5)]
    public void CountNights_returns_number_of_nights(int checkIn, int checkOut, int expected)
        => ReservationRules.CountNights(D(checkIn), D(checkOut)).Should().Be(expected);

    [Fact]
    public void CountNights_spans_month_boundary()
        => ReservationRules.CountNights(new DateOnly(2026, 1, 30), new DateOnly(2026, 2, 2)).Should().Be(3);

    [Theory]
    [InlineData(10, 11, true)]   // une nuit
    [InlineData(10, 10, false)]  // même jour
    [InlineData(12, 10, false)]  // départ avant l'arrivée
    public void IsValidStay_requires_checkout_after_checkin(int checkIn, int checkOut, bool expected)
        => ReservationRules.IsValidStay(D(checkIn), D(checkOut)).Should().Be(expected);

    [Theory]
    [InlineData(9, false)]   // hier
    [InlineData(10, true)]   // aujourd'hui
    [InlineData(11, true)]   // demain
    public void IsNotInPast_accepts_today_and_later(int checkIn, bool expected)
        => ReservationRules.IsNotInPast(D(checkIn), today: D(10)).Should().Be(expected);

    [Fact]
    public void IsNotInPast_compares_across_year_boundary()
        => ReservationRules.IsNotInPast(new DateOnly(2026, 12, 31), today: new DateOnly(2027, 1, 1)).Should().BeFalse();

    [Theory]
    [InlineData(110.00, 10, 13, 330.00)]  // 3 nuits
    [InlineData(75.50, 10, 11, 75.50)]    // 1 nuit
    [InlineData(0.00, 10, 15, 0.00)]      // tarif nul
    public void ComputeTotal_multiplies_nightly_price_by_nights(decimal nightlyPrice, int checkIn, int checkOut, decimal expected)
        => ReservationRules.ComputeTotal(nightlyPrice, D(checkIn), D(checkOut)).Should().Be(expected);

    [Theory]
    [InlineData(1, 0, 1, true)]
    [InlineData(2, 2, 4, true)]   // capacité atteinte exactement
    [InlineData(2, 1, 2, false)]  // capacité dépassée par un enfant
    [InlineData(3, 0, 2, false)]  // capacité dépassée par un adulte
    [InlineData(0, 1, 4, false)]  // aucun adulte
    [InlineData(1, -1, 4, false)] // nombre d'enfants négatif
    public void FitsCapacity_requires_one_adult_and_respects_capacity(int adults, int children, int capacity, bool expected)
        => ReservationRules.FitsCapacity(adults, children, capacity).Should().Be(expected);

    // Séjour [10, 15)
    [Theory]
    [InlineData(5)]   // avant l'arrivée
    [InlineData(10)]  // jour d'arrivée
    [InlineData(14)]  // dernière nuit
    public void IsCurrentOrUpcoming_returns_true_before_the_check_out_day(int today)
        => ReservationRules.IsCurrentOrUpcoming(D(today)).Compile()(
            new Reservation { CheckIn = D(10), CheckOut = D(15) }).Should().BeTrue();

    [Theory]
    [InlineData(15)]  // jour du départ : séjour terminé (intervalle demi-ouvert)
    [InlineData(20)]
    public void IsCurrentOrUpcoming_returns_false_from_the_check_out_day(int today)
        => ReservationRules.IsCurrentOrUpcoming(D(today)).Compile()(
            new Reservation { CheckIn = D(10), CheckOut = D(15) }).Should().BeFalse();
}
