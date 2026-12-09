using System.Globalization;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class RestaurantBookingConfiguration : IEntityTypeConfiguration<RestaurantBooking>
{
    public void Configure(EntityTypeBuilder<RestaurantBooking> builder)
    {
        // Contraintes CHECK générées depuis RestaurantRules : règles écrites une seule fois.
        var occupyingStatuses = string.Join(", ", RestaurantRules.OccupyingStatuses.Select(s => $"N'{s}'"));

        builder.ToTable("RestaurantBookings", t =>
        {
            // Début de créneau : dans le service, sur la grille, sans secondes ni fractions de seconde.
            t.HasCheckConstraint("CK_RestaurantBookings_StartTime", string.Create(CultureInfo.InvariantCulture,
                $"[StartTime] BETWEEN '{RestaurantRules.ServiceStart:HH:mm}' AND '{RestaurantRules.LastSlotStart:HH:mm}' AND DATEPART(MINUTE, [StartTime]) % {RestaurantRules.SlotStepMinutes} = 0 AND DATEPART(SECOND, [StartTime]) = 0 AND DATEPART(NANOSECOND, [StartTime]) = 0"));

            // Borne absolue ; la capacité de la table choisie est vérifiée par le service (RestaurantRules.FitsTable).
            t.HasCheckConstraint("CK_RestaurantBookings_PartySize", string.Create(CultureInfo.InvariantCulture,
                $"[PartySize] BETWEEN 1 AND {RestaurantRules.MaxTableCapacity}"));

            // Date d'annulation renseignée si et seulement si la réservation est annulée.
            t.HasCheckConstraint("CK_RestaurantBookings_Cancellation",
                $"([Status] = N'{RestaurantBookingStatus.Cancelled}' AND [CancelledAtUtc] IS NOT NULL) " +
                $"OR ([Status] <> N'{RestaurantBookingStatus.Cancelled}' AND [CancelledAtUtc] IS NULL)");
        });
        builder.HasKey(b => b.Id);

        // Largeur fixe, ASCII : MAX(Reference) sur un préfixe d'année donne le dernier numéro attribué.
        builder.Property(b => b.Reference)
            .HasMaxLength(RestaurantBookingReference.Length)
            .IsUnicode(false)
            .IsFixedLength()
            .IsRequired();
        builder.Property(b => b.Notes).HasMaxLength(RestaurantRules.MaxNotesLength);
        builder.Property(b => b.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(b => b.CreatedAtUtc).IsRequired();

        builder.HasOne(b => b.Customer)
            .WithMany()
            .HasForeignKey(b => b.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Une table qui a reçu des réservations ne se supprime pas : on la désactive.
        builder.HasOne(b => b.RestaurantTable)
            .WithMany()
            .HasForeignKey(b => b.RestaurantTableId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => b.Reference).IsUnique();

        // Filet de sécurité : deux réservations occupantes ne commencent pas au même moment sur la même table.
        // Il n'empêche pas un chevauchement décalé (19:00 et 20:00) : celui-ci est exclu par la vérification
        // RestaurantRules.OverlapsSlot dans la transaction Serializable de création. L'index sert aussi de
        // chemin de recherche (table, date) à cette vérification, ce qui resserre les verrous de plage.
        builder.HasIndex(b => new { b.RestaurantTableId, b.Date, b.StartTime })
            .IsUnique()
            .HasFilter($"[Status] IN ({occupyingStatuses})");

        // Historique d'un client trié par date (couvre aussi la clé étrangère CustomerId).
        builder.HasIndex(b => new { b.CustomerId, b.Date });
    }
}
