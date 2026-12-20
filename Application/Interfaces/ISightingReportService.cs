using WildTracker.Contracts.Common;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;

namespace WildTracker.Application.Interfaces;

public interface ISightingReportService
{
    Task<SightingReportDto> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<SightingReportDto>> SearchAsync(SightingReportSearchRequest request, CancellationToken cancellationToken = default);
    Task<SightingReportDto> CreateAsync(CreateSightingReportRequest request, Guid reportedByUserId, CancellationToken cancellationToken = default);
    Task<SightingReportDto> UpdateAsync(Guid id, UpdateSightingReportRequest request, CancellationToken cancellationToken = default);
    Task<SightingReportDto> ApproveAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SightingReportDto> RejectAsync(Guid id, CancellationToken cancellationToken = default);
    Task<SightingReportDto> ResolveAsync(Guid id, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
