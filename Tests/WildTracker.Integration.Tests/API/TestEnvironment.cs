using System.Net.Http.Headers;
using NUnit.Framework;
using Testcontainers.PostgreSql;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Auth;
using WildTracker.Integration.Tests.API.Clients;
using WildTracker.Integration.Tests.API.Data;
using WildTracker.Integration.Tests.API.Factory;

[assembly: Parallelizable(ParallelScope.Fixtures)]

namespace WildTracker.Integration.Tests.API;

/// <summary>
/// Runs once for every test under the WildTracker.Integration.Tests.API namespace:
/// one Postgres container + one in-process API for the whole run.
/// </summary>
[SetUpFixture]
public class TestEnvironment
{
    private static PostgreSqlContainer? _database;

    /// <summary>Connection string of the shared database; other databases can be created in the same container.</summary>
    public static string ConnectionString => _database!.GetConnectionString();

    public static WildTrackerApiFactory Factory { get; private set; } = null!;
    public static TokenProvider Tokens { get; private set; } = null!;
    public static ApiTestData Given { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        _database = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await _database.StartAsync();

        Factory = new WildTrackerApiFactory(_database.GetConnectionString());
        _ = Factory.Server; // boot the host now: EnsureCreated + DataSeeder

        Tokens = new TokenProvider(Factory);
        Given  = new ApiTestData(await CreateClientAsync(UserRole.Admin));
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (Factory is not null) await Factory.DisposeAsync();
        if (_database is not null) await _database.DisposeAsync();
    }

    public static WildTrackerApiClient CreateClient(string? bearerToken = null)
    {
        var http = Factory.CreateClient();
        if (bearerToken is not null)
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearerToken);
        return new WildTrackerApiClient(http);
    }

    public static async Task<WildTrackerApiClient> CreateClientAsync(UserRole? role) =>
        role is null ? CreateClient() : CreateClient(await Tokens.TokenAsync(role.Value));
}
