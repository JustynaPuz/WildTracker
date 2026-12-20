using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Respawn;
using WildTracker.Domain.Enums;
using WildTracker.Infrastructure.Persistence;
using WildTracker.Integration.Tests.API.Builders;
using WildTracker.Integration.Tests.API.Clients;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.API.Factory;

/// <summary>
/// A second API instance on its own database in the shared container. Use it for tests that assert
/// on global numbers (stats, totals): the database is wiped with Respawn before each test,
/// so results do not depend on the seed or on tests running in parallel elsewhere.
/// After a reset there are no users, so callers authenticate with forged JWTs (this instance does not check accounts against the DB).
/// </summary>
public sealed class IsolatedApi : IAsyncDisposable
{
    private readonly string _connectionString;
    private Respawner _respawner = null!;

    private IsolatedApi(string connectionString)
    {
        _connectionString = connectionString;
        Factory = new WildTrackerApiFactory(connectionString, checkAccounts: false);
    }

    public WildTrackerApiFactory Factory { get; }

    public static async Task<IsolatedApi> CreateAsync(string databaseName)
    {
        var shared = new NpgsqlConnectionStringBuilder(TestEnvironment.ConnectionString);
        await using (var admin = new NpgsqlConnection(shared.ConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", admin);
            await create.ExecuteNonQueryAsync();
        }

        var api = new IsolatedApi(new NpgsqlConnectionStringBuilder(shared.ConnectionString) { Database = databaseName }.ConnectionString);
        _ = api.Factory.Server; // boot: EnsureCreated (+ seed, wiped by the first reset)

        await using var connection = await api.OpenConnectionAsync();
        api._respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter        = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
        });
        return api;
    }

    public async Task ResetAsync()
    {
        await using var connection = await OpenConnectionAsync();
        await _respawner.ResetAsync(connection);
    }

    /// <summary>Arrange step that writes straight to the database (exact dates, statuses, counts).</summary>
    public async Task SeedAsync(Action<AppDbContext> arrange)
    {
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        arrange(db);
        // reports and notes in the arrange step may name a reporter or an animal that is not inserted; add placeholders
        await AutoParentsInterceptor.AddMissingParentsAsync(db, CancellationToken.None);
        await db.SaveChangesAsync();
    }

    public WildTrackerApiClient ClientAs(UserRole? role)
    {
        var http = Factory.CreateClient();
        if (role is not null)
        {
            var token = new TestJwtBuilder(Factory.JwtSettings).WithRole(role).Build();
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        return new WildTrackerApiClient(http);
    }

    public async ValueTask DisposeAsync() => await Factory.DisposeAsync();

    private async Task<NpgsqlConnection> OpenConnectionAsync()
    {
        var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }
}
