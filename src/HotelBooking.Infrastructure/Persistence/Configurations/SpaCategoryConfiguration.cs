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

        // Noms définitifs ; aucune description de catégorie n'est fournie pour l'instant.
        builder.HasData(
            Category(SeedData.SpaMassagesId, "Massages", 10,
                "Des massages pour relâcher les tensions et retrouver le calme, à l'huile d'argan ou en profondeur."),
            Category(SeedData.SpaHammamsId, "Hammams", 20,
                "Le rituel marocain du hammam, au savon noir beldi et au ghassoul, seul ou suivi d'un massage."),
            Category(SeedData.SpaFaceBodyId, "Soins du visage et du corps", 30,
                "Un soin du visage à l'argile blanche et à l'eau de rose, pour une peau nette et apaisée."),
            Category(SeedData.SpaHairBeautyId, "Coiffure et beauté", 40,
                "Coiffure et soins de beauté, bientôt proposés au spa."),
            Category(SeedData.SpaSportsId, "Activités sportives", 50,
                "Activités sportives au spa, bientôt proposées."));
    }

    private static SpaCategory Category(int id, string name, int sortOrder, string description) => new()
    {
        Id = id,
        Name = name,
        SortOrder = sortOrder,
        Description = description
    };
}
