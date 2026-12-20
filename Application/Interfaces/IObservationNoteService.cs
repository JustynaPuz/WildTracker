using WildTracker.Contracts.DTOs;

namespace WildTracker.Application.Interfaces;

public interface IObservationNoteService
{
    Task<IReadOnlyList<ObservationNoteDto>> GetByReportIdAsync(Guid reportId, CancellationToken cancellationToken = default);
    Task<ObservationNoteDto> GetByIdAsync(Guid reportId, Guid noteId, CancellationToken cancellationToken = default);
    Task<ObservationNoteDto> CreateAsync(Guid reportId, string content, Guid authorUserId, CancellationToken cancellationToken = default);
    Task<ObservationNoteDto> UpdateAsync(Guid reportId, Guid noteId, string content, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid reportId, Guid noteId, CancellationToken cancellationToken = default);
}
