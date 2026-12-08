using System.Globalization;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class SpaBookingRequestConfiguration : IEntityTypeConfiguration<SpaBookingRequest>
{
    public void Configure(EntityTypeBuilder<SpaBookingRequest> builder)
    {
        // Contrainte CHECK générée depuis SpaBookingRules : la plage horaire n'est écrite qu'une fois.
        builder.ToTable("SpaBookingRequests", t =>
            t.HasCheckConstraint("CK_SpaBookingRequests_RequestedTime",
                string.Create(CultureInfo.InvariantCulture,
                    $"[RequestedTime] BETWEEN '{SpaBookingRules.OpeningTime:HH:mm}' AND '{SpaBookingRules.ClosingTime:HH:mm}'")));
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Notes).HasMaxLength(SpaBookingRules.MaxNotesLength);
        builder.Property(r => r.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(r => r.CreatedAtUtc).IsRequired();

        builder.HasOne(r => r.Customer)
            .WithMany()
            .HasForeignKey(r => r.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);

        // Une prestation qui a reçu des demandes ne se supprime pas : on la désactive.
        builder.HasOne(r => r.SpaService)
            .WithMany()
            .HasForeignKey(r => r.SpaServiceId)
            .OnDelete(DeleteBehavior.Restrict);

        // Historique d'un client trié par date souhaitée (couvre aussi la clé étrangère CustomerId).
        builder.HasIndex(r => new { r.CustomerId, r.RequestedDate });
    }
}
