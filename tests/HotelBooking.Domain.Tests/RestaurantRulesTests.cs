using System.Globalization;
using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;

namespace HotelBooking.Domain.Tests;

public class RestaurantRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 9);

    private static TimeOnly T(string time) => TimeOnly.Parse(time, CultureInfo.InvariantCulture);

    [Fact]
    public void Service_runs_from_12_00_to_22_30_with_90_minute_slots_every_30_minutes()
    {
        RestaurantRules.ServiceStart.Should().Be(new TimeOnly(12, 0));
        RestaurantRules.ServiceEnd.Should().Be(new TimeOnly(22, 30));
        RestaurantRules.SlotDurationMinutes.Should().Be(90);
        RestaurantRules.SlotStepMinutes.Should().Be(30);
        RestaurantRules.LastSlotStart.Should().Be(new TimeOnly(21, 0));
    }

    [Theory]
    [InlineData("11:30", false)]     // avant le service
    [InlineData("12:00", true)]      // premier créneau
    [InlineData("12:15", false)]     // hors grille
    [InlineData("19:30", true)]
    [InlineData("21:00", true)]      // dernier créneau : se termine à 22:30
    [InlineData("21:30", false)]     // finirait après 22:30
    [InlineData("22:30", false)]     // fin du service
    [InlineData("12:00:01", false)]  // secondes
    [InlineData("00:00", false)]
    public void IsValidSlot_accepts_half_hours_from_12_00_to_21_00(string time, bool expected)
        => RestaurantRules.IsValidSlot(T(time)).Should().Be(expected);

    [Fact]
    public void IsValidSlot_rejects_fractions_of_a_second()
        => RestaurantRules.IsValidSlot(new TimeOnly(12, 0).Add(TimeSpan.FromTicks(1))).Should().BeFalse();

    [Fact]
    public void SlotStarts_lists_the_19_valid_slots_in_order()
    {
        RestaurantRules.SlotStarts.Should().HaveCount(19);
        RestaurantRules.SlotStarts[0].Should().Be(new TimeOnly(12, 0));
        RestaurantRules.SlotStarts[^1].Should().Be(new TimeOnly(21, 0));
        RestaurantRules.SlotStarts.Should().BeInAscendingOrder();
        RestaurantRules.SlotStarts.Should().OnlyContain(s => RestaurantRules.IsValidSlot(s));
    }

    [Fact]
    public void SlotEnd_is_start_plus_90_minutes()
    {
        RestaurantRules.SlotEnd(T("19:00")).Should().Be(T("20:30"));
        RestaurantRules.SlotEnd(T("21:00")).Should().Be(T("22:30"));
    }

    [Fact]
    public void SlotEnd_rejects_an_invalid_slot()
        => FluentActions.Invoking(() => RestaurantRules.SlotEnd(T("21:30")))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(12, true)]
    [InlineData(13, false)]
    [InlineData(-1, false)]
    public void IsValidTableCapacity_accepts_1_to_12(int capacity, bool expected)
        => RestaurantRules.IsValidTableCapacity(capacity).Should().Be(expected);

    [Theory]
    [InlineData(0, 4, false)]
    [InlineData(1, 4, true)]
    [InlineData(4, 4, true)]
    [InlineData(5, 4, false)]
    [InlineData(-1, 4, false)]
    public void FitsTable_accepts_1_to_capacity(int partySize, int capacity, bool expected)
        => RestaurantRules.FitsTable(partySize, capacity).Should().Be(expected);

    [Theory]
    [InlineData(0, "18:30", "18:00", true)]   // plus tard aujourd'hui
    [InlineData(0, "18:00", "18:00", false)]  // commence maintenant : refusé
    [InlineData(0, "12:00", "18:00", false)]  // déjà passé aujourd'hui
    [InlineData(-1, "21:00", "08:00", false)] // hier
    [InlineData(1, "12:00", "23:00", true)]   // demain, même s'il est tard
    public void IsNotInPast_compares_date_then_time(int dayOffset, string start, string now, bool expected)
        => RestaurantRules.IsNotInPast(Today.AddDays(dayOffset), T(start), Today, T(now)).Should().Be(expected);

    [Theory]
    [InlineData("19:00", "19:00", true)]   // même créneau
    [InlineData("19:00", "19:30", true)]   // +30
    [InlineData("19:00", "20:00", true)]   // +60
    [InlineData("19:00", "20:30", false)]  // contigu : demi-ouvert
    [InlineData("19:00", "18:30", true)]   // −30
    [InlineData("19:00", "18:00", true)]   // −60
    [InlineData("19:00", "17:30", false)]  // contigu avant
    [InlineData("12:00", "21:00", false)]
    public void SlotsOverlap_uses_half_open_intervals(string a, string b, bool expected)
    {
        RestaurantRules.SlotsOverlap(Today, T(a), Today, T(b)).Should().Be(expected);
        RestaurantRules.SlotsOverlap(Today, T(b), Today, T(a)).Should().Be(expected);
    }

    [Fact]
    public void SlotsOverlap_is_false_on_different_dates()
        => RestaurantRules.SlotsOverlap(Today, T("19:00"), Today.AddDays(1), T("19:00")).Should().BeFalse();

    [Fact]
    public void SlotsOverlap_rejects_an_invalid_slot()
        => FluentActions.Invoking(() => RestaurantRules.SlotsOverlap(Today, T("19:00"), Today, T("19:15")))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Fact]
    public void OverlapsSlot_selects_bookings_whose_slot_overlaps_on_the_same_date()
    {
        var bookings = new[]
        {
            Booking(1, Today, "17:30"),               // contigu avant
            Booking(2, Today, "18:00"),               // chevauche
            Booking(3, Today, "19:00"),               // même créneau
            Booking(4, Today, "20:00"),               // chevauche
            Booking(5, Today, "20:30"),               // contigu après
            Booking(6, Today.AddDays(1), "19:00")     // autre date
        };

        var predicate = RestaurantRules.OverlapsSlot(Today, T("19:00")).Compile();

        bookings.Where(predicate).Select(b => b.Id).Should().BeEquivalentTo(new[] { 2, 3, 4 });
    }

    [Theory]
    [InlineData("11:30")]
    [InlineData("21:30")]
    [InlineData("19:15")]
    public void OverlapsSlot_rejects_an_invalid_slot(string start)
        => FluentActions.Invoking(() => RestaurantRules.OverlapsSlot(Today, T(start)))
            .Should().Throw<ArgumentOutOfRangeException>();

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("T1", true)]
    [InlineData("  Terrasse  ", true)]
    public void IsValidTableName_requires_1_to_40_characters_after_trim(string? name, bool expected)
        => RestaurantRules.IsValidTableName(name).Should().Be(expected);

    [Fact]
    public void IsValidTableName_accepts_40_and_rejects_41_characters()
    {
        RestaurantRules.IsValidTableName(new string('a', 40)).Should().BeTrue();
        RestaurantRules.IsValidTableName(new string('a', 41)).Should().BeFalse();
    }

    [Fact]
    public void NormalizeTableName_trims()
        => RestaurantRules.NormalizeTableName("  Patio 2 ").Should().Be("Patio 2");

    [Fact]
    public void NormalizeTableName_rejects_null()
        => FluentActions.Invoking(() => RestaurantRules.NormalizeTableName(null!))
            .Should().Throw<ArgumentNullException>();

    [Fact]
    public void IsValidNotes_accepts_null_and_up_to_500_characters()
    {
        RestaurantRules.IsValidNotes(null).Should().BeTrue();
        RestaurantRules.IsValidNotes(new string('a', 500)).Should().BeTrue();
        RestaurantRules.IsValidNotes(new string('a', 501)).Should().BeFalse();
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Anniversaire  ", "Anniversaire")]
    public void NormalizeNotes_trims_and_turns_blank_into_null(string? notes, string? expected)
        => RestaurantRules.NormalizeNotes(notes).Should().Be(expected);

    [Fact]
    public void CanBeBooked_requires_an_active_table()
    {
        RestaurantRules.CanBeBooked(new RestaurantTable { IsActive = true }).Should().BeTrue();
        RestaurantRules.CanBeBooked(new RestaurantTable { IsActive = false }).Should().BeFalse();
    }

    [Fact]
    public void CanBeBooked_rejects_null()
        => FluentActions.Invoking(() => RestaurantRules.CanBeBooked(null!))
            .Should().Throw<ArgumentNullException>();

    [Theory]
    [InlineData(RestaurantBookingStatus.Confirmed, true)]
    [InlineData(RestaurantBookingStatus.Cancelled, false)]
    public void CanCancel_only_a_confirmed_booking(RestaurantBookingStatus status, bool expected)
        => RestaurantRules.CanCancel(status).Should().Be(expected);

    [Theory]
    [InlineData(true, 4, 0)]
    [InlineData(true, 4, 1)]
    [InlineData(true, 4, 4)]
    [InlineData(true, 4, 5)]
    [InlineData(false, 4, 2)]
    public void IsBookableFor_matches_CanBeBooked_and_FitsTable(bool isActive, int capacity, int partySize)
    {
        var table = new RestaurantTable { IsActive = isActive, Capacity = capacity };

        RestaurantRules.IsBookableFor(partySize).Compile()(table)
            .Should().Be(RestaurantRules.CanBeBooked(table) && RestaurantRules.FitsTable(partySize, capacity));
    }

    [Fact]
    public void CancellationDeadline_is_two_hours_before_the_slot()
        => RestaurantRules.CancellationDeadline(Today, T("12:00")).Should().Be(Today.ToDateTime(T("10:00")));

    [Theory]
    [InlineData("2026-12-09", "16:00", true)]   // 3 h avant
    [InlineData("2026-12-09", "17:00", true)]   // exactement 2 h avant : borne incluse
    [InlineData("2026-12-09", "17:01", false)]  // 1 h 59 avant
    [InlineData("2026-12-09", "19:30", false)]  // créneau déjà commencé
    [InlineData("2026-12-08", "23:30", true)]   // la veille
    public void CanCancelAt_accepts_until_exactly_two_hours_before_the_slot(string today, string now, bool expected)
        => RestaurantRules.CanCancelAt(
                RestaurantBookingStatus.Confirmed, Today, T("19:00"),
                DateOnly.Parse(today, CultureInfo.InvariantCulture), T(now))
            .Should().Be(expected);

    [Fact]
    public void CanCancelAt_rejects_a_cancelled_booking_even_before_the_deadline()
        => RestaurantRules.CanCancelAt(
                RestaurantBookingStatus.Cancelled, Today, T("19:00"), Today.AddDays(-1), T("12:00"))
            .Should().BeFalse();

    [Fact]
    public void Only_confirmed_bookings_occupy_a_table()
        => RestaurantRules.OccupyingStatuses.Should().BeEquivalentTo(new[] { RestaurantBookingStatus.Confirmed });

    private static RestaurantBooking Booking(int id, DateOnly date, string start)
        => new() { Id = id, Date = date, StartTime = T(start) };
}
