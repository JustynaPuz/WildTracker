namespace WildTracker.Integration.Tests.API.Clients;

/// <summary>RFC 9110 problem details as returned by ExceptionHandlingMiddleware and [ApiController] validation.</summary>
public sealed record ApiProblem
{
    public string? Type { get; init; }
    public string? Title { get; init; }
    public int? Status { get; init; }
    public string? Detail { get; init; }
    public Dictionary<string, string[]>? Errors { get; init; }

    public string[] ErrorsFor(string field) =>
        Errors?.FirstOrDefault(e => string.Equals(e.Key, field, StringComparison.OrdinalIgnoreCase)).Value ?? [];
}
