using WildTracker.Contracts.DTOs;

namespace WildTracker.Application.Interfaces;

public interface IStatsService
{
    Task<StatsSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SightingsBySpeciesDto>> GetBySpeciesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<SightingsByMonthDto>> GetByMonthAsync(int months = 12, CancellationToken cancellationToken = default);
}
