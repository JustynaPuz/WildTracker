using NUnit.Framework;
using Testcontainers.PostgreSql;

namespace WildTracker.Integration.Tests.Persistence;

/// <summary>
/// Runs once for every test under the WildTracker.Integration.Tests.Persistence namespace:
/// one Postgres container for the whole run. No API host and no HTTP: these tests talk to the
/// repositories and the DbContext directly, so they check the integration of the Infrastructure layer
/// with a real PostgreSQL database (mappings, constraints, translated LINQ queries).
/// </summary>
[SetUpFixture]
public class PersistenceEnvironment
{
    private static PostgreSqlContainer? _database;

    /// <summary>Connection string of the container's default database; each fixture creates its own database next to it.</summary>
    public static string ConnectionString => _database!.GetConnectionString();

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        _database = new PostgreSqlBuilder("postgres:16-alpine").Build();
        await _database.StartAsync();
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        if (_database is not null) await _database.DisposeAsync();
    }
}
