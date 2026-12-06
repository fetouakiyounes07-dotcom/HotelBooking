using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class PaymentConfiguration : IEntityTypeConfiguration<Payment>
{
    public void Configure(EntityTypeBuilder<Payment> builder)
    {
        builder.ToTable("Payments", t => t.HasCheckConstraint("CK_Payments_Amount", "[Amount] > 0"));
        builder.HasKey(p => p.Id);

        builder.Property(p => p.Amount).HasPrecision(12, 2);
        builder.Property(p => p.Method).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(p => p.Reference).HasMaxLength(100);

        // Un paiement est une trace financière : pas de suppression en cascade.
        builder.HasOne(p => p.Reservation)
            .WithMany(r => r.Payments)
            .HasForeignKey(p => p.ReservationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(p => p.ReservationId);

        builder.HasData(
            new Payment
            {
                Id = 1, ReservationId = 1, Amount = 330.00m, Method = PaymentMethod.Card,
                PaidAt = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc), Reference = "SEED-PAY-0001"
            });
    }
}
