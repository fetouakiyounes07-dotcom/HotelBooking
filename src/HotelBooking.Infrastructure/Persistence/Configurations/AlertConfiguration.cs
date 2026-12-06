using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class AlertConfiguration : IEntityTypeConfiguration<Alert>
{
    public void Configure(EntityTypeBuilder<Alert> builder)
    {
        builder.ToTable("Alerts");
        builder.HasKey(a => a.Id);

        builder.Property(a => a.Type).HasConversion<string>().HasMaxLength(30).IsRequired();
        builder.Property(a => a.Severity).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(a => a.Message).HasMaxLength(1000).IsRequired();
        builder.Property(a => a.CreatedAtUtc).IsRequired();

        builder.HasOne(a => a.Reservation)
            .WithMany(r => r.Alerts)
            .HasForeignKey(a => a.ReservationId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(a => new { a.IsRead, a.CreatedAtUtc });
        builder.HasIndex(a => a.ReservationId);

        builder.HasData(
            new Alert
            {
                Id = 1, Type = AlertType.PaymentPending, Severity = AlertSeverity.Warning,
                Message = "Paiement en attente pour la réservation n°2.",
                CreatedAtUtc = SeedData.CreatedAtUtc, IsRead = false, ReservationId = 2
            },
            new Alert
            {
                Id = 2, Type = AlertType.RoomMaintenance, Severity = AlertSeverity.Info,
                Message = "Chambre 302 bloquée du 05/01/2027 au 20/01/2027 (rénovation).",
                CreatedAtUtc = SeedData.CreatedAtUtc, IsRead = false, ReservationId = null
            });
    }
}
