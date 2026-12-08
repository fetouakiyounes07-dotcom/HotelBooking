using HotelBooking.Application.Abstractions;
using HotelBooking.Application.Spa;
using HotelBooking.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HotelBooking.Infrastructure.Spa;

/// <summary>Catalogue du spa lu en base, sans suivi des entités, projeté directement vers les DTO (une requête).</summary>
public sealed class SpaCatalog : ISpaCatalog
{
    private readonly HotelDbContext _db;

    public SpaCatalog(HotelDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<SpaCategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default)
        => await _db.SpaCategories.AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .Select(c => new SpaCategoryDto(
                c.Id,
                c.Name,
                c.Description,
                c.SortOrder,
                c.Services
                    .Where(s => s.IsActive)
                    .OrderBy(s => s.Name)
                    .ThenBy(s => s.Id)
                    .Select(s => new SpaServiceDto(s.Id, s.Name, s.Description, s.DurationMinutes, s.Price))
                    .ToList()))
            .ToListAsync(cancellationToken);

    public Task<SpaServiceDetailDto?> GetServiceAsync(int id, CancellationToken cancellationToken = default)
        => _db.SpaServices.AsNoTracking()
            .Where(s => s.Id == id)
            .Select(s => new SpaServiceDetailDto(
                s.Id, s.CategoryId, s.Category.Name, s.Name, s.Description, s.DurationMinutes, s.Price, s.IsActive))
            .SingleOrDefaultAsync(cancellationToken);
}
