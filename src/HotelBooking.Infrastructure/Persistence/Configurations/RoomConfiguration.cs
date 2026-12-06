using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class RoomConfiguration : IEntityTypeConfiguration<Room>
{
    public void Configure(EntityTypeBuilder<Room> builder)
    {
        builder.ToTable("Rooms", t => t.HasCheckConstraint("CK_Rooms_Floor", "[Floor] >= 0"));
        builder.HasKey(r => r.Id);

        builder.Property(r => r.Number).HasMaxLength(10).IsRequired();

        builder.HasOne(r => r.RoomType)
            .WithMany(rt => rt.Rooms)
            .HasForeignKey(r => r.RoomTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(r => r.Number).IsUnique();

        builder.HasData(
            new Room { Id = 1, Number = "101", Floor = 1, RoomTypeId = SeedData.RoomTypeSimpleId, IsActive = true },
            new Room { Id = 2, Number = "102", Floor = 1, RoomTypeId = SeedData.RoomTypeSimpleId, IsActive = true },
            new Room { Id = 3, Number = "103", Floor = 1, RoomTypeId = SeedData.RoomTypeDoubleId, IsActive = true },
            new Room { Id = 4, Number = "201", Floor = 2, RoomTypeId = SeedData.RoomTypeDoubleId, IsActive = true },
            new Room { Id = 5, Number = "202", Floor = 2, RoomTypeId = SeedData.RoomTypeDoubleId, IsActive = true },
            new Room { Id = 6, Number = "203", Floor = 2, RoomTypeId = SeedData.RoomTypeDoubleId, IsActive = true },
            new Room { Id = 7, Number = "301", Floor = 3, RoomTypeId = SeedData.RoomTypeSuiteId, IsActive = true },
            new Room { Id = 8, Number = "302", Floor = 3, RoomTypeId = SeedData.RoomTypeSuiteId, IsActive = true });
    }
}
