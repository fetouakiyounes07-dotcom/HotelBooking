using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HotelBooking.Infrastructure.Persistence;

/// <summary>Fabrique utilisée par les outils EF Core (dotnet ef) au moment de la conception.</summary>
public class HotelDbContextFactory : IDesignTimeDbContextFactory<HotelDbContext>
{
    public const string DesignTimeConnectionString =
        @"Server=localhost\SQLEXPRESS;Database=HotelBookingDb;Trusted_Connection=True;TrustServerCertificate=True";

    public HotelDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<HotelDbContext>()
            .UseSqlServer(DesignTimeConnectionString)
            .Options;

        return new HotelDbContext(options);
    }
}
