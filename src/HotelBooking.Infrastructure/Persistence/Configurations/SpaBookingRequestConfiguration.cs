using System.Globalization;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class SpaBookingRequestConfiguration : IEntityTypeConfiguration<SpaBookingRequest>
{
    public void Configure(EntityTypeBuilder<SpaBookingRequest> builder)
    {
        // Contraintes CHECK générées depuis SpaBookingRules et SpaRequestStatusRules : règles écrites une seule fois.
        var decidedStatuses = string.Join(", ", Enum.GetValues<SpaRequestStatus>()
            .Where(SpaRequestStatusRules.IsStaffDecision)
            .Select(s => $"'{s}'"));

        builder.ToTable("SpaBookingRequests", t =>
        {
            t.HasCheckConstraint("CK_SpaBookingRequests_RequestedTime",
                string.Create(CultureInfo.InvariantCulture,
                    $"[RequestedTime] BETWEEN '{SpaBookingRules.OpeningTime:HH:mm}' AND '{SpaBookingRules.ClosingTime:HH:mm}'"));

            // Auteur et date de décision : renseignés ensemble, et seulement pour une demande confirmée ou refusée.
            t.HasCheckConstraint("CK_SpaBookingRequests_Decision",
                $"([Status] IN ({decidedStatuses}) AND [DecidedByUserId] IS NOT NULL AND [DecidedAtUtc] IS NOT NULL) " +
                $"OR ([Status] NOT IN ({decidedStatuses}) AND [DecidedByUserId] IS NULL AND [DecidedAtUtc] IS NULL)");

            // Le motif n'existe que pour un refus.
            t.HasCheckConstraint("CK_SpaBookingRequests_DeclineReason",
                $"[DeclineReason] IS NULL OR [Status] = '{SpaRequestStatus.Declined}'");
        });
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Notes).HasMaxLength(SpaBookingRules.MaxNotesLength);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.CreatedAtUtc).IsRequired();
        builder.Property(r => r.DeclineReason).HasMaxLength(SpaRequestStatusRules.MaxDeclineReasonLength);

        builder.HasOne(r => r.Customer)
            .WithMany()
            .HasForeignKey(r => r.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Une prestation qui a reçu des demandes ne se supprime pas : on la désactive.
        builder.HasOne(r => r.SpaService)
            .WithMany()
            .HasForeignKey(r => r.SpaServiceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Un compte du personnel qui a décidé des demandes ne se supprime pas : on le désactive.
        builder.HasOne(r => r.DecidedByUser)
            .WithMany()
            .HasForeignKey(r => r.DecidedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Historique d'un client trié par date souhaitée (couvre aussi la clé étrangère CustomerId).
        builder.HasIndex(r => new { r.CustomerId, r.RequestedDate });
    }
}
