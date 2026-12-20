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

    [Test]
    public async Task Same_reference_time_gives_the_same_data()
    {
        var reference = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

        await using (var context = Database.CreateContext())
            await DataSeeder.SeedAsync(context, reference);
        var first = await SnapshotAsync();

        await Database.ResetAsync();
        await using (var context = Database.CreateContext())
            await DataSeeder.SeedAsync(context, reference);
        var second = await SnapshotAsync();

        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public async Task Report_dates_are_counted_from_the_reference_time()
    {
        var reference = new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc);

        await using (var context = Database.CreateContext())
            await DataSeeder.SeedAsync(context, reference);
        var baseline = await SnapshotAsync();

        await Database.ResetAsync();
        await using (var context = Database.CreateContext())
            await DataSeeder.SeedAsync(context, reference.AddDays(10));
        var shifted = await SnapshotAsync();

        Assert.That(shifted.Select(s => s.ObservedAtUtc),
            Is.EqualTo(baseline.Select(s => s.ObservedAtUtc.AddDays(10))));
        Assert.That(shifted.All(s => s.ObservedAtUtc <= reference.AddDays(10)), "no seeded report may lie in the future");
    }

    [Test]
    public async Task Last_seen_of_each_animal_equals_its_newest_report_that_was_not_rejected()
    {
        await using (var context = Database.CreateContext())
            await DataSeeder.SeedAsync(context, new DateTime(2026, 3, 1, 12, 0, 0, DateTimeKind.Utc));

        await using var read = Database.CreateContext();
        var animals = await read.Animals.AsNoTracking().ToListAsync();
        var reports = await read.SightingReports.AsNoTracking().ToListAsync();

        Assert.Multiple(() =>
        {
            foreach (var animal in animals)
            {
                var expected = reports
                    .Where(r => r.AnimalId == animal.Id && r.Status != WildTracker.Domain.Enums.ReportStatus.Rejected)
                    .Select(r => (DateTime?)r.ObservedAtUtc)
                    .Max();
                Assert.That(animal.LastSeenAtUtc, Is.EqualTo(expected), animal.Identifier);
            }
        });
    }

    private async Task<List<(string Animal, DateTime ObservedAtUtc, WildTracker.Domain.Enums.ReportStatus Status, string? Description)>> SnapshotAsync()
    {
        await using var context = Database.CreateContext();
        var rows = await context.SightingReports.AsNoTracking()
            .Join(context.Animals, r => r.AnimalId, a => a.Id,
                  (r, a) => new { a.Identifier, r.ObservedAtUtc, r.Status, r.Description })
            .ToListAsync();
        return rows.OrderBy(x => x.Identifier).ThenBy(x => x.ObservedAtUtc).ThenBy(x => x.Description)
                   .Select(x => (x.Identifier, x.ObservedAtUtc, x.Status, x.Description)).ToList();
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
