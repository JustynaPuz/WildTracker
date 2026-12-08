using NUnit.Framework;

namespace WildTracker.Integration.Tests.Persistence.Support;

/// <summary>
/// Every fixture gets its own database (fixtures run in parallel), wiped before each test.
/// </summary>
public abstract class PersistenceTestBase
{
    protected TestDatabase Database { get; private set; } = null!;

    [OneTimeSetUp]
    public async Task CreateDatabaseAsync() =>
        Database = await TestDatabase.CreateAsync($"persistence_{GetType().Name.ToLowerInvariant()}");

    [SetUp]
    public Task ResetDatabaseAsync() => Database.ResetAsync();
}
