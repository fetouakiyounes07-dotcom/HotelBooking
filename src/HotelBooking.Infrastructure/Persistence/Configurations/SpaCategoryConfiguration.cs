using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class SpaCategoryConfiguration : IEntityTypeConfiguration<SpaCategory>
{
    public void Configure(EntityTypeBuilder<SpaCategory> builder)
    {
        builder.ToTable("SpaCategories");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.Name).HasMaxLength(SpaRules.MaxNameLength).IsRequired();
        builder.Property(c => c.Description).HasMaxLength(SpaRules.MaxDescriptionLength);

        builder.HasIndex(c => c.Name).IsUnique();
        builder.HasIndex(c => c.SortOrder);

        // Seed provisoire : noms de catégories définitifs, descriptions « à compléter ».
        builder.HasData(
            Category(SeedData.SpaMassagesId, "Massages", 10),
            Category(SeedData.SpaHammamsId, "Hammams", 20),
            Category(SeedData.SpaFaceBodyId, "Soins du visage et du corps", 30),
            Category(SeedData.SpaHairBeautyId, "Coiffure et beauté", 40),
            Category(SeedData.SpaSportsId, "Activités sportives", 50));
    }

    private static SpaCategory Category(int id, string name, int sortOrder) => new()
    {
        Id = id,
        Name = name,
        SortOrder = sortOrder,
        Description = SeedData.SpaPlaceholderCategoryDescription
    };
}
