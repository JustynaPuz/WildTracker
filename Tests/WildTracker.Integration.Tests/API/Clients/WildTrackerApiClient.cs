namespace WildTracker.Integration.Tests.API.Clients;

/// <summary>Entry point for tests: one instance = one caller identity (anonymous or a bearer token).</summary>
public sealed class WildTrackerApiClient(HttpClient http)
{
    public HttpClient Http { get; } = http;

    public AuthClient    Auth    { get; } = new(http);
    public AnimalsClient Animals { get; } = new(http);
    public ReportsClient Reports { get; } = new(http);
    public NotesClient   Notes   { get; } = new(http);
    public UsersClient   Users   { get; } = new(http);
    public StatsClient   Stats   { get; } = new(http);
}
