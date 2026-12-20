using Microsoft.EntityFrameworkCore;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Repositories;

namespace WildTracker.Infrastructure.Persistence.Repositories;

public class StatsRepository : IStatsRepository
{
    private readonly AppDbContext _context;
    private readonly TimeProvider _timeProvider;

    public StatsRepository(AppDbContext context, TimeProvider? timeProvider = null)
    {
        _context      = context;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<int> CountAnimalsAsync(CancellationToken cancellationToken = default)
        => _context.Animals.CountAsync(cancellationToken);

    public Task<int> CountUsersAsync(CancellationToken cancellationToken = default)
        => _context.Users.CountAsync(cancellationToken);

    public Task<int> CountNotesAsync(CancellationToken cancellationToken = default)
        => _context.ObservationNotes.CountAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<ReportStatus, int>> GetReportCountsByStatusAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _context.SightingReports
            .AsNoTracking()
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(x => x.Status, x => x.Count);
    }

    public async Task<IReadOnlyList<(string Species, int Count)>> GetReportsBySpeciesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _context.SightingReports
            .AsNoTracking()
            .Where(r => r.Status != ReportStatus.Rejected)
            .Join(_context.Animals,
                  r => r.AnimalId,
                  a => a.Id,
                  (_, a) => a.Species)
            .GroupBy(s => s)
            .Select(g => new { Species = g.Key.ToString(), Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToListAsync(cancellationToken);

        return rows.Select(x => (x.Species, x.Count)).ToList();
    }

    public async Task<IReadOnlyList<(int Year, int Month, int Count)>> GetReportsByMonthAsync(int months, CancellationToken cancellationToken = default)
    {
        // whole calendar months: the current one and the (months - 1) before it
        var now   = _timeProvider.GetUtcNow().UtcDateTime;
        var since = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1 - months);

        var rows = await _context.SightingReports
            .AsNoTracking()
            .Where(r => r.ObservedAtUtc >= since && r.Status != ReportStatus.Rejected)
            .GroupBy(r => new { r.ObservedAtUtc.Year, r.ObservedAtUtc.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Count = g.Count() })
            .OrderBy(x => x.Year).ThenBy(x => x.Month)
            .ToListAsync(cancellationToken);

        return rows.Select(x => (x.Year, x.Month, x.Count)).ToList();
    }
}
