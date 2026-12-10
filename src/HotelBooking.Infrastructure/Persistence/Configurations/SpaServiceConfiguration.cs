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

        // Catalogue réel du spa, tarifs en dirhams (MAD). Les identifiants 1 à 5 gardent leur catégorie.
        builder.HasData(
            Service(1, SeedData.SpaMassagesId, "Massage Relaxant à l'Huile d'Argan", 60, 550m,
                "Massage du corps entier aux huiles essentielles de fleur d'oranger."),
            Service(2, SeedData.SpaMassagesId, "Massage Tonifiant Deep Tissue", 60, 650m,
                "Massage profond ciblé sur les tensions musculaires."),
            Service(3, SeedData.SpaHammamsId, "Hammam Traditionnel Marocain", 45, 350m,
                "Gommage au savon noir beldi, gant de kessa et ghassoul."),
            Service(4, SeedData.SpaHammamsId, "Rituel Royal Hammam & Massage", 90, 750m,
                "Hammam complet suivi d'un massage relaxant à l'huile d'argan chaude."),
            Service(5, SeedData.SpaFaceBodyId, "Soin du Visage Éclat Orient", 50, 480m,
                "Nettoyage doux, masque d'argile blanche et massage à l'eau de rose."));
    }

    private static SpaService Service(int id, int categoryId, string name, int durationMinutes, decimal price, string description) => new()
    {
        Id = id,
        CategoryId = categoryId,
        Name = name,
        Description = description,
        DurationMinutes = durationMinutes,
        Price = price,
        IsActive = true
    };
}
