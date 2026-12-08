using System.Globalization;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class SpaServiceConfiguration : IEntityTypeConfiguration<SpaService>
{
    public void Configure(EntityTypeBuilder<SpaService> builder)
    {
        // Contraintes CHECK générées depuis SpaRules : la règle n'est écrite qu'une fois.
        builder.ToTable("SpaServices", t =>
        {
            t.HasCheckConstraint("CK_SpaServices_DurationMinutes", string.Create(CultureInfo.InvariantCulture,
                $"[DurationMinutes] BETWEEN {SpaRules.MinDurationMinutes} AND {SpaRules.MaxDurationMinutes}"));
            t.HasCheckConstraint("CK_SpaServices_Price", string.Create(CultureInfo.InvariantCulture,
                $"[Price] >= {SpaRules.MinPrice}"));
        });
        builder.HasKey(s => s.Id);

        builder.Property(s => s.Name).HasMaxLength(SpaRules.MaxNameLength).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(SpaRules.MaxDescriptionLength);
        builder.Property(s => s.Price).HasPrecision(10, 2);
        builder.Property(s => s.IsActive).HasDefaultValue(true);

        // Supprimer une catégorie qui contient encore des prestations est refusé.
        builder.HasOne(s => s.Category)
            .WithMany(c => c.Services)
            .HasForeignKey(s => s.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.CategoryId, s.Name }).IsUnique();

        // Seed provisoire : 2 prestations par catégorie, intitulés, descriptions et tarifs « à compléter ».
        builder.HasData(
            Service(1, SeedData.SpaMassagesId, "Massage 1 (à compléter)", 60),
            Service(2, SeedData.SpaMassagesId, "Massage 2 (à compléter)", 90),
            Service(3, SeedData.SpaHammamsId, "Hammam 1 (à compléter)", 45),
            Service(4, SeedData.SpaHammamsId, "Hammam 2 (à compléter)", 60),
            Service(5, SeedData.SpaFaceBodyId, "Soin 1 (à compléter)", 60),
            Service(6, SeedData.SpaFaceBodyId, "Soin 2 (à compléter)", 75),
            Service(7, SeedData.SpaHairBeautyId, "Prestation beauté 1 (à compléter)", 30),
            Service(8, SeedData.SpaHairBeautyId, "Prestation beauté 2 (à compléter)", 60),
            Service(9, SeedData.SpaSportsId, "Activité 1 (à compléter)", 45),
            Service(10, SeedData.SpaSportsId, "Activité 2 (à compléter)", 60));
    }

    private static SpaService Service(int id, int categoryId, string name, int durationMinutes) => new()
    {
        Id = id,
        CategoryId = categoryId,
        Name = name,
        Description = SeedData.SpaPlaceholderServiceDescription,
        DurationMinutes = durationMinutes,
        Price = SeedData.SpaPlaceholderPrice,
        IsActive = true
    };
}
