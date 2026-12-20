using WildTracker.Domain.Entities;

namespace WildTracker.Domain.Repositories;

public interface IObservationNoteRepository
{
    Task<ObservationNote?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ObservationNote>> GetByReportIdAsync(Guid reportId, CancellationToken cancellationToken = default);
    Task AddAsync(ObservationNote entity, CancellationToken cancellationToken = default);
    Task UpdateAsync(ObservationNote entity, CancellationToken cancellationToken = default);
    Task DeleteAsync(ObservationNote entity, CancellationToken cancellationToken = default);
}
