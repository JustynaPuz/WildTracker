namespace WildTracker.Domain.Queries;

/// <summary>Single source of truth for paging limits, so the query and the reported metadata always agree.</summary>
public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    // the upper limit keeps (page - 1) * pageSize within int
    public static int NormalizePage(int page) => Math.Clamp(page, 1, int.MaxValue / MaxPageSize);

    public static int NormalizePageSize(int pageSize) => Math.Clamp(pageSize, 1, MaxPageSize);
}
