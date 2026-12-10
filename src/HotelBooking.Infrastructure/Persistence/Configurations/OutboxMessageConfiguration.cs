using HotelBooking.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("OutboxMessages", t =>
        {
            t.HasCheckConstraint("CK_OutboxMessages_Attempts", "[Attempts] >= 0");
        });

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Kind).HasConversion<string>().HasMaxLength(64).IsRequired();
        builder.Property(m => m.Status).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(m => m.LastError).HasMaxLength(200);

        // Le worker cherche les messages « en attente et échus » : index sur ces deux colonnes.
        builder.HasIndex(m => new { m.Status, m.NextAttemptAtUtc });
    }
}
