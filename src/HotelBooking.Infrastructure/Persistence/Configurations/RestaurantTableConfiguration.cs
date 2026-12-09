using System.Globalization;
using HotelBooking.Domain.Entities;
using HotelBooking.Domain.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class RestaurantTableConfiguration : IEntityTypeConfiguration<RestaurantTable>
{
    public void Configure(EntityTypeBuilder<RestaurantTable> builder)
    {
        // Contraintes CHECK générées depuis RestaurantRules : la règle n'est écrite qu'une fois.
        builder.ToTable("RestaurantTables", t =>
        {
            t.HasCheckConstraint("CK_RestaurantTables_Capacity", string.Create(CultureInfo.InvariantCulture,
                $"[Capacity] BETWEEN {RestaurantRules.MinTableCapacity} AND {RestaurantRules.MaxTableCapacity}"));

            // Nom non vide une fois les espaces retirés (LEN ignore déjà les espaces de fin).
            t.HasCheckConstraint("CK_RestaurantTables_Name", "LEN(LTRIM([Name])) >= 1");
        });
        builder.HasKey(t => t.Id);

        builder.Property(t => t.Name).HasMaxLength(RestaurantRules.MaxTableNameLength).IsRequired();
        builder.Property(t => t.IsActive).HasDefaultValue(true);

        builder.HasIndex(t => t.Name).IsUnique();

        // Seed provisoire : 6 tables, à ajuster au plan de salle réel.
        builder.HasData(
            Table(1, "T1", 2),
            Table(2, "T2", 2),
            Table(3, "T3", 4),
            Table(4, "T4", 4),
            Table(5, "T5", 6),
            Table(6, "T6", 8));
    }

    private static RestaurantTable Table(int id, string name, int capacity) => new()
    {
        Id = id,
        Name = name,
        Capacity = capacity,
        IsActive = true
    };
}
