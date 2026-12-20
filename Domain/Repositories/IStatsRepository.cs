using WildTracker.Domain.Enums;

namespace WildTracker.Domain.Repositories;

public interface IStatsRepository
{
    Task<int> CountAnimalsAsync(CancellationToken cancellationToken = default);
    Task<int> CountUsersAsync(CancellationToken cancellationToken = default);
    Task<int> CountNotesAsync(CancellationToken cancellationToken = default);
    /// <summary>Number of reports per status; a status without reports is missing from the result.</summary>
    Task<IReadOnlyDictionary<ReportStatus, int>> GetReportCountsByStatusAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(string Species, int Count)>> GetReportsBySpeciesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<(int Year, int Month, int Count)>> GetReportsByMonthAsync(int months, CancellationToken cancellationToken = default);
}
