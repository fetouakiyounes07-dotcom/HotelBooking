using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customers");
        builder.HasKey(c => c.Id);

        builder.Property(c => c.FirstName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.LastName).HasMaxLength(100).IsRequired();
        builder.Property(c => c.Email).HasMaxLength(256).IsRequired();
        builder.Property(c => c.Phone).HasMaxLength(30).IsRequired();
        builder.Property(c => c.Address).HasMaxLength(300);
        builder.Property(c => c.Country).HasMaxLength(100);
        builder.Property(c => c.CreatedAtUtc).IsRequired();

        builder.HasOne(c => c.User)
            .WithOne(u => u.CustomerProfile)
            .HasForeignKey<Customer>(c => c.UserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(c => c.Email);
        builder.HasIndex(c => new { c.LastName, c.FirstName });
        builder.HasIndex(c => c.UserId).IsUnique().HasFilter("[UserId] IS NOT NULL");

        // Clients fictifs (domaine example.com réservé à la documentation), sans compte utilisateur.
        builder.HasData(
            new Customer
            {
                Id = 1, FirstName = "Claire", LastName = "Martin", Email = "claire.martin@example.com",
                Phone = "+33 1 00 00 00 01", Address = "1 rue de l'Exemple, Paris", Country = "France",
                CreatedAtUtc = SeedData.CreatedAtUtc
            },
            new Customer
            {
                Id = 2, FirstName = "Karim", LastName = "Benali", Email = "karim.benali@example.com",
                Phone = "+212 5 00 00 00 02", Address = null, Country = "Maroc",
                CreatedAtUtc = SeedData.CreatedAtUtc
            },
            new Customer
            {
                Id = 3, FirstName = "Sofia", LastName = "Rossi", Email = "sofia.rossi@example.com",
                Phone = "+39 06 0000 0003", Address = "Via Esempio 3, Roma", Country = "Italie",
                CreatedAtUtc = SeedData.CreatedAtUtc
            });
    }
}
