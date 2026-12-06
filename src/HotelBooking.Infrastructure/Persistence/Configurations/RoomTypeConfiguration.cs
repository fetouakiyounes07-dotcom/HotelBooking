using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class RoomTypeConfiguration : IEntityTypeConfiguration<RoomType>
{
    public void Configure(EntityTypeBuilder<RoomType> builder)
    {
        builder.ToTable("RoomTypes", t =>
        {
            t.HasCheckConstraint("CK_RoomTypes_Capacity", "[Capacity] > 0");
            t.HasCheckConstraint("CK_RoomTypes_PricePerNight", "[PricePerNight] > 0");
        });
        builder.HasKey(rt => rt.Id);

        builder.Property(rt => rt.Name).HasMaxLength(100).IsRequired();
        builder.Property(rt => rt.Description).HasMaxLength(1000);
        builder.Property(rt => rt.PricePerNight).HasPrecision(10, 2);

        builder.HasIndex(rt => rt.Name).IsUnique();

        builder.HasData(
            new RoomType
            {
                Id = SeedData.RoomTypeSimpleId, Name = "Simple", Capacity = 1,
                PricePerNight = SeedData.SimplePrice, Description = "Chambre individuelle avec lit simple."
            },
            new RoomType
            {
                Id = SeedData.RoomTypeDoubleId, Name = "Double", Capacity = 2,
                PricePerNight = SeedData.DoublePrice, Description = "Chambre double avec grand lit."
            },
            new RoomType
            {
                Id = SeedData.RoomTypeSuiteId, Name = "Suite", Capacity = 4,
                PricePerNight = SeedData.SuitePrice, Description = "Suite avec salon séparé."
            });
    }
}
