using FluentAssertions;
using HotelBooking.Domain.Entities;
using HotelBooking.Infrastructure.Spa;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Tests;

/// <summary>S'appuie sur le seed provisoire du spa : 5 catégories, 2 prestations actives chacune.</summary>
public class SpaCatalogTests : IClassFixture<SqlServerDatabaseFixture>
{
    private readonly SqlServerDatabaseFixture _fixture;

    public SpaCatalogTests(SqlServerDatabaseFixture fixture)
    {
        _fixture = fixture;
    }

    private async Task<IReadOnlyList<Application.Spa.SpaCategoryDto>> GetCategoriesAsync()
    {
        await using var db = _fixture.CreateContext();
        return await new SpaCatalog(db).GetCategoriesAsync();
    }

    [Fact]
    public async Task GetCategories_returns_seeded_categories_sorted_by_sort_order()
    {
        var categories = await GetCategoriesAsync();

        categories.Select(c => c.Name).Should().ContainInOrder(
            "Massages", "Hammams", "Soins du visage et du corps", "Coiffure et beauté", "Activités sportives");
        categories.Select(c => c.SortOrder).Should().BeInAscendingOrder();
    }

    [Fact]
    public async Task GetCategories_returns_active_services_sorted_by_name()
    {
        var massages = (await GetCategoriesAsync()).Single(c => c.Name == "Massages");

        massages.Services.Select(s => s.Name).Should().Equal("Massage Relaxant à l'Huile d'Argan", "Massage Tonifiant Deep Tissue");
        massages.Services.Should().OnlyContain(s => s.DurationMinutes >= 15 && s.DurationMinutes <= 240 && s.Price >= 0);
    }

    [Fact]
    public async Task GetCategories_excludes_inactive_services_but_keeps_empty_categories()
    {
        await using (var db = _fixture.CreateContext())
        {
            var category = new SpaCategory { Name = "Catégorie de test", SortOrder = 999 };
            category.Services.Add(new SpaService
            {
                Name = "Prestation retirée", DurationMinutes = 30, Price = 10m, IsActive = false
            });
            db.SpaCategories.Add(category);
            await db.SaveChangesAsync();
        }

        var categories = await GetCategoriesAsync();

        var testCategory = categories.Last();
        testCategory.Name.Should().Be("Catégorie de test");
        testCategory.Services.Should().BeEmpty();
    }

    [Theory]
    [InlineData(14, 10)]
    [InlineData(241, 10)]
    [InlineData(60, -1)]
    public async Task Database_rejects_services_breaking_spa_rules(int durationMinutes, decimal price)
    {
        await using var db = _fixture.CreateContext();
        db.SpaServices.Add(new SpaService
        {
            CategoryId = 1, Name = $"Invalide {durationMinutes} {price}", DurationMinutes = durationMinutes, Price = price
        });

        var act = () => db.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>();
    }
}
