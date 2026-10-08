using WildTracker.Domain.Enums;

namespace WildTracker.Domain.Queries;

public class AnimalFilter
{
    public Species? Species { get; init; }
    public AnimalHealthStatus? HealthStatus { get; init; }
    public string? SearchTerm { get; init; }
    private readonly int _page = 1;
    private readonly int _pageSize = Paging.DefaultPageSize;

    public int Page     { get => _page;     init => _page = Paging.NormalizePage(value); }
    public int PageSize { get => _pageSize; init => _pageSize = Paging.NormalizePageSize(value); }
}
