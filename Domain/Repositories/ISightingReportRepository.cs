using WildTracker.Domain.Entities;
using WildTracker.Domain.Queries;

namespace WildTracker.Domain.Repositories;

public interface ISightingReportRepository
{
    Task<SightingReport?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<(IReadOnlyList<SightingReport> Items, int TotalCount)> SearchAsync(SightingReportFilter filter, CancellationToken cancellationToken = default);
    /// <summary>Number of all reports of the animal, whatever their status.</summary>
    Task<int> CountByAnimalAsync(Guid animalId, CancellationToken cancellationToken = default);
    /// <summary>The newest reports of the animal that were not rejected, newest first, at most <paramref name="limit"/>.</summary>
    Task<IReadOnlyList<SightingReport>> GetLatestByAnimalAsync(Guid animalId, int limit, CancellationToken cancellationToken = default);
    /// <summary>Date of the newest report of the animal that was not rejected.</summary>
    Task<DateTime?> GetLatestObservedAtAsync(Guid animalId, CancellationToken cancellationToken = default);
    Task AddAsync(SightingReport entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(SightingReport entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(SightingReport entity, CancellationToken cancellationToken = default);
}
