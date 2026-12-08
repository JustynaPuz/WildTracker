using WildTracker.Domain.Common;
using WildTracker.Domain.Enums;

namespace WildTracker.Domain.Queries;

public class SightingReportFilter
{
    public Guid? AnimalId { get; init; }
    public string? AnimalSearchTerm { get; init; }
    public Species? Species { get; init; }
    public Guid? ReportedByUserId { get; init; }
    public ReportStatus? Status { get; init; }
    public bool ExcludeRejected { get; init; }
    private readonly DateTime? _from;
    private readonly DateTime? _to;

    // query parameters such as ?from=2026-05-01 arrive with Kind=Unspecified, which Npgsql refuses to send
    public DateTime? From { get => _from; init => _from = value is null ? null : DomainGuard.Utc(value.Value); }
    public DateTime? To   { get => _to;   init => _to   = value is null ? null : DomainGuard.Utc(EndOfDayIfDateOnly(value.Value)); }
    private readonly int _page = 1;
    private readonly int _pageSize = Paging.DefaultPageSize;

    public int Page     { get => _page;     init => _page = Paging.NormalizePage(value); }
    public int PageSize { get => _pageSize; init => _pageSize = Paging.NormalizePageSize(value); }

    // ?to=2026-05-01 means "up to and including that day"; 10 ticks = 1 microsecond, the precision of PostgreSQL
    private static DateTime EndOfDayIfDateOnly(DateTime to) =>
        to.Kind == DateTimeKind.Unspecified && to.TimeOfDay == TimeSpan.Zero && to.Date < DateTime.MaxValue.Date
            ? to.AddDays(1).AddTicks(-10)
            : to;
}
