using WildTracker.Application.Interfaces;
using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Repositories;

namespace WildTracker.Application.Services;

public class StatsService : IStatsService
{
    private readonly IStatsRepository _repo;

    public StatsService(IStatsRepository repo) => _repo = repo;

    public async Task<StatsSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        // Sequential — EF Core's scoped DbContext does not support concurrent operations
        var totalAnimals = await _repo.CountAnimalsAsync(cancellationToken);
        var totalUsers   = await _repo.CountUsersAsync(cancellationToken);
        var totalNotes   = await _repo.CountNotesAsync(cancellationToken);
        var byStatus     = await _repo.GetReportCountsByStatusAsync(cancellationToken);

        var pending  = byStatus.GetValueOrDefault(ReportStatus.Pending);
        var verified = byStatus.GetValueOrDefault(ReportStatus.Verified);
        var rejected = byStatus.GetValueOrDefault(ReportStatus.Rejected);
        var resolved = byStatus.GetValueOrDefault(ReportStatus.Resolved);

        return new StatsSummaryDto
        {
            TotalAnimals    = totalAnimals,
            TotalUsers      = totalUsers,
            TotalNotes      = totalNotes,
            PendingReports  = pending,
            VerifiedReports = verified,
            RejectedReports = rejected,
            ResolvedReports = resolved,
            TotalReports    = pending + verified + rejected + resolved,
        };
    }

    public async Task<IReadOnlyList<SightingsBySpeciesDto>> GetBySpeciesAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _repo.GetReportsBySpeciesAsync(cancellationToken);
        return rows.Select(r => new SightingsBySpeciesDto { Species = r.Species, Count = r.Count })
                   .ToList();
    }

    public async Task<IReadOnlyList<SightingsByMonthDto>> GetByMonthAsync(int months = 12, CancellationToken cancellationToken = default)
    {
        var rows = await _repo.GetReportsByMonthAsync(Math.Clamp(months, 1, 36), cancellationToken);
        return rows.Select(r => new SightingsByMonthDto { Year = r.Year, Month = r.Month, Count = r.Count })
                   .ToList();
    }
}
