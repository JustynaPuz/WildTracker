using Microsoft.EntityFrameworkCore;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Queries;
using WildTracker.Domain.Repositories;

namespace WildTracker.Infrastructure.Persistence.Repositories;

public class SightingReportRepository : ISightingReportRepository
{
    private readonly AppDbContext _context;

    public SightingReportRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<SightingReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await _context.SightingReports.FindAsync([id], cancellationToken);

    public async Task<(IReadOnlyList<SightingReport> Items, int TotalCount)> SearchAsync(SightingReportFilter filter, CancellationToken cancellationToken = default)
    {
        var query = _context.SightingReports.AsNoTracking().AsQueryable();

        if (filter.AnimalId.HasValue)
            query = query.Where(x => x.AnimalId == filter.AnimalId);

        if (!string.IsNullOrWhiteSpace(filter.AnimalSearchTerm))
        {
            var term = filter.AnimalSearchTerm.ToLower();
            query = query.Where(x => _context.Animals.Any(a =>
                a.Id == x.AnimalId && (a.Name.ToLower().Contains(term) || a.Identifier.ToLower().Contains(term))));
        }

        if (filter.ReportedByUserId.HasValue)
            query = query.Where(x => x.ReportedByUserId == filter.ReportedByUserId);

        if (filter.Species.HasValue)
        {
            var species = filter.Species.Value;
            query = query.Where(x => _context.Animals.Any(a => a.Id == x.AnimalId && a.Species == species));
        }

        if (filter.Status.HasValue)
            query = query.Where(x => x.Status == filter.Status);

        if (filter.ExcludeRejected)
            query = query.Where(x => x.Status != ReportStatus.Rejected);

        if (filter.From.HasValue)
            query = query.Where(x => x.ObservedAtUtc >= filter.From);

        if (filter.To.HasValue)
            query = query.Where(x => x.ObservedAtUtc <= filter.To);

        var total = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderByDescending(x => x.ObservedAtUtc)
            .Skip((filter.Page - 1) * filter.PageSize)
            .Take(filter.PageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<int> CountByAnimalAsync(Guid animalId, CancellationToken cancellationToken = default)
        => _context.SightingReports.CountAsync(x => x.AnimalId == animalId, cancellationToken);

    public async Task<IReadOnlyList<SightingReport>> GetLatestByAnimalAsync(Guid animalId, int limit, CancellationToken cancellationToken = default)
        => await _context.SightingReports
            .AsNoTracking()
            .Where(x => x.AnimalId == animalId && x.Status != ReportStatus.Rejected)
            .OrderByDescending(x => x.ObservedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);

    public Task<DateTime?> GetLatestObservedAtAsync(Guid animalId, CancellationToken cancellationToken = default)
        => _context.SightingReports
            .Where(x => x.AnimalId == animalId && x.Status != ReportStatus.Rejected)
            .MaxAsync(x => (DateTime?)x.ObservedAtUtc, cancellationToken);

    public async Task AddAsync(SightingReport entity, CancellationToken cancellationToken = default)
    {
        await _context.SightingReports.AddAsync(entity, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(SightingReport entity, CancellationToken cancellationToken = default)
    {
        if (_context.Entry(entity).State == EntityState.Detached)
            _context.SightingReports.Update(entity);

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(SightingReport entity, CancellationToken cancellationToken = default)
    {
        _context.SightingReports.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
