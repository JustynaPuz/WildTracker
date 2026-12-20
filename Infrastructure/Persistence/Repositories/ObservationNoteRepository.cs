using Microsoft.EntityFrameworkCore;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Repositories;

namespace WildTracker.Infrastructure.Persistence.Repositories;

public class ObservationNoteRepository : IObservationNoteRepository
{
    private readonly AppDbContext _context;

    public ObservationNoteRepository(AppDbContext context) => _context = context;

    public async Task<ObservationNote?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => await _context.ObservationNotes.FindAsync([id], cancellationToken);

    public async Task<IReadOnlyList<ObservationNote>> GetByReportIdAsync(Guid reportId, CancellationToken cancellationToken = default)
        => await _context.ObservationNotes
            .AsNoTracking()
            .Where(x => x.SightingReportId == reportId)
            .OrderBy(x => x.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public async Task AddAsync(ObservationNote entity, CancellationToken cancellationToken = default)
    {
        await _context.ObservationNotes.AddAsync(entity, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateAsync(ObservationNote entity, CancellationToken cancellationToken = default)
    {
        if (_context.Entry(entity).State == EntityState.Detached)
            _context.ObservationNotes.Update(entity);

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task DeleteAsync(ObservationNote entity, CancellationToken cancellationToken = default)
    {
        _context.ObservationNotes.Remove(entity);
        await _context.SaveChangesAsync(cancellationToken);
    }
}
