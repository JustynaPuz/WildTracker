using WildTracker.Domain.Enums;

namespace WildTracker.Domain.Queries;

public class SightingReportFilter
{
    public Guid? AnimalId { get; init; }
    public string? AnimalSearchTerm { get; init; }
    public Species? Species { get; init; }
    public Guid? ReportedByUserId { get; init; }
    public ReportStatus? Status { get; init; }
    public DateTime? From { get; init; }
    public DateTime? To { get; init; }
    private readonly int _page = 1;
    private readonly int _pageSize = Paging.DefaultPageSize;

    public int Page     { get => _page;     init => _page = Paging.NormalizePage(value); }
    public int PageSize { get => _pageSize; init => _pageSize = Paging.NormalizePageSize(value); }
}
