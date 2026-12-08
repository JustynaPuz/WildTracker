using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using WildTracker.Infrastructure.Persistence;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

[TestFixture]
public class DataSeederTests : PersistenceTestBase
{
    [Test]
    public async Task Seeds_an_empty_database_once_and_is_idempotent()
    {
        await using (var context = Database.CreateContext())
            await DataSeeder.SeedAsync(context);

        var first = await CountsAsync();

        await using (var context = Database.CreateContext())
            await DataSeeder.SeedAsync(context);

        var second = await CountsAsync();

        Assert.Multiple(() =>
        {
            Assert.That(first.Animals, Is.GreaterThan(0));
            Assert.That(first.Users, Is.GreaterThan(0));
            Assert.That(first.Reports, Is.GreaterThan(0));
            Assert.That(second, Is.EqualTo(first));
        });
    }

    [Test]
    public async Task Seeded_reports_reference_existing_animals_and_users()
    {
        await using (var context = Database.CreateContext())
            await DataSeeder.SeedAsync(context);

        var orphanAnimals = await Database.ScalarAsync<long>(
            "SELECT COUNT(*) FROM \"SightingReports\" r WHERE NOT EXISTS (SELECT 1 FROM \"Animals\" a WHERE a.\"Id\" = r.\"AnimalId\")");
        var orphanUsers = await Database.ScalarAsync<long>(
            "SELECT COUNT(*) FROM \"SightingReports\" r WHERE NOT EXISTS (SELECT 1 FROM \"Users\" u WHERE u.\"Id\" = r.\"ReportedByUserId\")");

        Assert.Multiple(() =>
        {
            Assert.That(orphanAnimals, Is.EqualTo(0));
            Assert.That(orphanUsers, Is.EqualTo(0));
        });
    }

    private async Task<(int Animals, int Users, int Reports, int Notes)> CountsAsync()
    {
        await using var context = Database.CreateContext();
        return (await context.Animals.CountAsync(),
                await context.Users.CountAsync(),
                await context.SightingReports.CountAsync(),
                await context.ObservationNotes.CountAsync());
    }
}
