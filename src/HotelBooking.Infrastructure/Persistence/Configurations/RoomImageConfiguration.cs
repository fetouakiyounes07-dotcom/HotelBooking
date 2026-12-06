using HotelBooking.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace HotelBooking.Infrastructure.Persistence.Configurations;

public class RoomImageConfiguration : IEntityTypeConfiguration<RoomImage>
{
    public void Configure(EntityTypeBuilder<RoomImage> builder)
    {
        builder.ToTable("RoomImages", t => t.HasCheckConstraint("CK_RoomImages_SortOrder", "[SortOrder] >= 0"));
        builder.HasKey(i => i.Id);

        builder.Property(i => i.FileName).HasMaxLength(260).IsRequired();

        builder.HasOne(i => i.RoomType)
            .WithMany(rt => rt.Images)
            .HasForeignKey(i => i.RoomTypeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(i => new { i.RoomTypeId, i.SortOrder });

        builder.HasData(
            new RoomImage { Id = 1, RoomTypeId = SeedData.RoomTypeSimpleId, FileName = "simple-1.jpg", SortOrder = 0 },
            new RoomImage { Id = 2, RoomTypeId = SeedData.RoomTypeDoubleId, FileName = "double-1.jpg", SortOrder = 0 },
            new RoomImage { Id = 3, RoomTypeId = SeedData.RoomTypeDoubleId, FileName = "double-2.jpg", SortOrder = 1 },
            new RoomImage { Id = 4, RoomTypeId = SeedData.RoomTypeSuiteId, FileName = "suite-1.jpg", SortOrder = 0 },
            new RoomImage { Id = 5, RoomTypeId = SeedData.RoomTypeSuiteId, FileName = "suite-2.jpg", SortOrder = 1 });
    }
}
