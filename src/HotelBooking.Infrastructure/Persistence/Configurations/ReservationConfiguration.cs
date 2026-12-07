using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class ReservationConfiguration : IEntityTypeConfiguration<Reservation>
{
    public void Configure(EntityTypeBuilder<Reservation> builder)
    {
        builder.ToTable("Reservations", t =>
        {
            // Séjour demi-ouvert [CheckIn, CheckOut) : au moins une nuit.
            t.HasCheckConstraint("CK_Reservations_Dates", "[CheckOut] > [CheckIn]");
            t.HasCheckConstraint("CK_Reservations_Adults", "[Adults] >= 1");
            t.HasCheckConstraint("CK_Reservations_Children", "[Children] >= 0");
            t.HasCheckConstraint("CK_Reservations_NightlyPrice", "[NightlyPrice] >= 0");
            t.HasCheckConstraint("CK_Reservations_TotalAmount", "[TotalAmount] >= 0");
        });
        builder.HasKey(r => r.Id);

        // Largeur fixe, ASCII : MAX(Reference) sur un préfixe d'année donne le dernier numéro attribué.
        builder.Property(r => r.Reference)
            .HasMaxLength(ReservationReference.Length)
            .IsUnicode(false)
            .IsFixedLength()
            .IsRequired();
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.NightlyPrice).HasPrecision(10, 2);
        builder.Property(r => r.TotalAmount).HasPrecision(12, 2);
        builder.Property(r => r.CreatedAtUtc).IsRequired();

        builder.HasOne(r => r.Customer)
            .WithMany(c => c.Reservations)
            .HasForeignKey(r => r.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Room)
            .WithMany(room => room.Reservations)
            .HasForeignKey(r => r.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        // Index pour la vérification de disponibilité (chevauchement par chambre) et le filtrage par statut.
        builder.HasIndex(r => new { r.RoomId, r.CheckIn, r.CheckOut });
        builder.HasIndex(r => r.Reference).IsUnique();
        builder.HasIndex(r => r.Status);
        builder.HasIndex(r => r.CustomerId);

        // Aucun chevauchement sur une même chambre : 1 et 2 sont contiguës sur la 103
        // ([10/01, 13/01) puis [13/01, 15/01)), la 3 est sur la 301.
        var checkIn1 = new DateOnly(2027, 1, 10);
        var checkOut1 = new DateOnly(2027, 1, 13);
        var checkIn2 = new DateOnly(2027, 1, 13);
        var checkOut2 = new DateOnly(2027, 1, 15);
        var checkIn3 = new DateOnly(2027, 2, 1);
        var checkOut3 = new DateOnly(2027, 2, 5);

        builder.HasData(
            new Reservation
            {
                Id = 1, Reference = ReservationReference.Format(SeedData.CreatedAtUtc.Year, 1), CustomerId = 1, RoomId = 3,
                CheckIn = checkIn1, CheckOut = checkOut1, Adults = 2, Children = 0,
                Status = ReservationStatus.Confirmed,
                NightlyPrice = SeedData.DoublePrice,
                TotalAmount = SeedData.Total(SeedData.DoublePrice, checkIn1, checkOut1), // 3 × 110 = 330
                CreatedAtUtc = SeedData.CreatedAtUtc
            },
            new Reservation
            {
                Id = 2, Reference = ReservationReference.Format(SeedData.CreatedAtUtc.Year, 2), CustomerId = 2, RoomId = 3,
                CheckIn = checkIn2, CheckOut = checkOut2, Adults = 1, Children = 0,
                Status = ReservationStatus.Pending,
                NightlyPrice = SeedData.DoublePrice,
                TotalAmount = SeedData.Total(SeedData.DoublePrice, checkIn2, checkOut2), // 2 × 110 = 220
                CreatedAtUtc = SeedData.CreatedAtUtc
            },
            new Reservation
            {
                Id = 3, Reference = ReservationReference.Format(SeedData.CreatedAtUtc.Year, 3), CustomerId = 3, RoomId = 7,
                CheckIn = checkIn3, CheckOut = checkOut3, Adults = 2, Children = 2,
                Status = ReservationStatus.Confirmed,
                NightlyPrice = SeedData.SuitePrice,
                TotalAmount = SeedData.Total(SeedData.SuitePrice, checkIn3, checkOut3), // 4 × 220 = 880
                CreatedAtUtc = SeedData.CreatedAtUtc
            });
    }
}
