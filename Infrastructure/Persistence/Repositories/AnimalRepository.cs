using Microsoft.EntityFrameworkCore;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Queries;
using WildTracker.Domain.Repositories;

namespace WildTracker.Infrastructure.Persistence.Repositories;

public class AnimalRepository : IAnimalRepository
{
    private readonly AppDbContext _context;

    public AnimalRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Animal?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await _context.Animals.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<Animal>> GetAllAsync(CancellationToken cancellationToken = default)
        => await _context.Animals.AsNoTracking().OrderBy(a => a.Name).ToListAsync(cancellationToken);

    // the Identifier column is citext, so this equality is case-insensitive and can use the unique index
    public async Task<bool> ExistsByIdentifierAsync(string identifier, CancellationToken cancellationToken = default)
        => await _context.Animals.AnyAsync(a => a.Identifier == identifier, cancellationToken);

    public async Task<(IReadOnlyList<Animal> Items, int TotalCount)> SearchAsync(AnimalFilter filter, CancellationToken cancellationToken = default)
    {
        var query = _context.Animals.AsNoTracking().AsQueryable();

        if (filter.Species.HasValue)
            query = query.Where(a => a.Species == filter.Species.Value);

        if (filter.HealthStatus.HasValue)
            query = query.Where(a => a.HealthStatus == filter.HealthStatus.Value);

        if (!string.IsNullOrWhiteSpace(filter.SearchTerm))
        {
            var term = filter.SearchTerm.ToLower();
            query = query.Where(a => a.Name.ToLower().Contains(term) || a.Identifier.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(a => a.Name)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public async Task AddAsync(Animal entity, CancellationToken cancellationToken = default)
    {
        await _context.Animals.AddAsync(entity, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(Animal entity, CancellationToken cancellationToken = default)
    {
        // a tracked entity already knows what changed; only a detached one has to be attached and marked modified
        if (_context.Entry(entity).State == EntityState.Detached)
            _context.Animals.Update(entity);

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(Animal entity, CancellationToken cancellationToken = default)
    {
        _context.Animals.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
