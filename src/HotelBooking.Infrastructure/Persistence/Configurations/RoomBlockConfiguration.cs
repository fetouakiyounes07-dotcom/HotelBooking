using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class RoomBlockConfiguration : IEntityTypeConfiguration<RoomBlock>
{
    public void Configure(EntityTypeBuilder<RoomBlock> builder)
    {
        // Intervalle demi-ouvert [StartDate, EndDate) : au moins un jour.
        builder.ToTable("RoomBlocks", t => t.HasCheckConstraint("CK_RoomBlocks_Dates", "[EndDate] > [StartDate]"));
        builder.HasKey(b => b.Id);

        builder.Property(b => b.Reason).HasMaxLength(500).IsRequired();

        builder.HasOne(b => b.Room)
            .WithMany(r => r.Blocks)
            .HasForeignKey(b => b.RoomId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(b => new { b.RoomId, b.StartDate, b.EndDate });

        // Chambre 302 : aucune réservation de seed ne la concerne.
        builder.HasData(
            new RoomBlock
            {
                Id = 1, RoomId = 8,
                StartDate = new DateOnly(2027, 1, 5), EndDate = new DateOnly(2027, 1, 20),
                Reason = "Rénovation de la salle de bain"
            });
    }
}
