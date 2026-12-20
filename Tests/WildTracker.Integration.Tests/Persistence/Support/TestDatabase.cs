using Microsoft.EntityFrameworkCore;
using Npgsql;
using Respawn;
using WildTracker.Infrastructure.Persistence;

namespace WildTracker.Integration.Tests.Persistence.Support;

/// <summary>
/// A database of its own in the shared container, with the schema created by EF Core (EnsureCreated, as in Program.cs).
/// ResetAsync wipes all rows with Respawn, so every test starts from an empty database.
/// </summary>
public sealed class TestDatabase
{
    private readonly string _connectionString;
    private Respawner _respawner = null!;

    private TestDatabase(string connectionString) => _connectionString = connectionString;

    public static async Task<TestDatabase> CreateAsync(string databaseName)
    {
        var shared = new NpgsqlConnectionStringBuilder(PersistenceEnvironment.ConnectionString);
        await using (var admin = new NpgsqlConnection(shared.ConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", admin);
            await create.ExecuteNonQueryAsync();
        }

        var database = new TestDatabase(
            new NpgsqlConnectionStringBuilder(shared.ConnectionString) { Database = databaseName }.ConnectionString);

        await using (var context = database.CreateContext(autoParents: false))
            await context.Database.EnsureCreatedAsync();

        await using var connection = await database.OpenConnectionAsync();
        database._respawner = await Respawner.CreateAsync(connection, new RespawnerOptions
        {
            DbAdapter        = DbAdapter.Postgres,
            SchemasToInclude = ["public"],
        });
        return database;
    }

    /// <summary>A new context: use one for the arrange/act step and a fresh one to read back, so nothing comes from the change tracker.</summary>
    /// <param name="autoParents">When true (the default) missing animals and users that reports or notes point to are inserted
    /// automatically; pass false to see the real foreign-key behaviour.</param>
    public AppDbContext CreateContext(bool autoParents = true)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_connectionString);
        if (autoParents)
            options.AddInterceptors(new AutoParentsInterceptor());
        return new AppDbContext(options.Options);
    }

    public async Task ResetAsync()
    {
        await using var connection = await OpenConnectionAsync();
        await _respawner.ResetAsync(connection);
    }

    /// <summary>Reads one value with plain SQL, to check what is really stored in a column.</summary>
    public async Task<T?> ScalarAsync<T>(string sql, params (string Name, object Value)[] parameters)
    {
        await using var connection = await OpenConnectionAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);
        var result = await command.ExecuteScalarAsync();
        return result is null or DBNull ? default : (T)result;
    }

    private async Task<NpgsqlConnection> OpenConnectionAsync()
    {
        var connection = new NpgsqlConnection(_connectionString);
        await connection.OpenAsync();
        return connection;
    }
}
