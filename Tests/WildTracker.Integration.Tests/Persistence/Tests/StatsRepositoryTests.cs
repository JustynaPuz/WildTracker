using NUnit.Framework;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Infrastructure.Persistence.Repositories;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

[TestFixture]
public class StatsRepositoryTests : PersistenceTestBase
{
    [Test]
    public async Task Counts_rows_and_reports_by_status()
    {
        var wolf = TestData.Animal("WOLF-T-1", "Wolf");
        var user = TestData.User();
        var pending  = TestData.Report(wolf.Id, user.Id);
        var verified = TestData.Report(wolf.Id, user.Id);
        verified.Approve();
        var rejected = TestData.Report(wolf.Id, user.Id);
        rejected.Reject();

        await using (var context = Database.CreateContext())
        {
            await new AnimalRepository(context).AddAsync(wolf);
            await new AppUserRepository(context).AddAsync(user);
            var reports = new SightingReportRepository(context);
            foreach (var report in new[] { pending, verified, rejected })
                await reports.AddAsync(report);
            await new ObservationNoteRepository(context).AddAsync(new ObservationNote(pending.Id, user.Id, "Test note."));
        }

        await using var read = Database.CreateContext();
        var stats = new StatsRepository(read);
        var animals = await stats.CountAnimalsAsync();
        var users   = await stats.CountUsersAsync();
        var notes   = await stats.CountNotesAsync();
        var byStatus = await stats.GetReportCountsByStatusAsync();
        var pendingCount  = byStatus.GetValueOrDefault(ReportStatus.Pending);
        var verifiedCount = byStatus.GetValueOrDefault(ReportStatus.Verified);
        var rejectedCount = byStatus.GetValueOrDefault(ReportStatus.Rejected);
        var resolvedCount = byStatus.GetValueOrDefault(ReportStatus.Resolved);

        Assert.Multiple(() =>
        {
            Assert.That(animals, Is.EqualTo(1));
            Assert.That(users, Is.EqualTo(1));
            Assert.That(notes, Is.EqualTo(1));
            Assert.That(pendingCount, Is.EqualTo(1));
            Assert.That(verifiedCount, Is.EqualTo(1));
            Assert.That(rejectedCount, Is.EqualTo(1));
            Assert.That(resolvedCount, Is.EqualTo(0));
        });
    }

    [Test]
    public async Task Reports_by_species_are_grouped_and_sorted_by_count()
    {
        var wolf = TestData.Animal("WOLF-T-1", "Wolf", Species.Wolf);
        var fox  = TestData.Animal("FOX-T-1", "Fox", Species.Fox);
        await using (var context = Database.CreateContext())
        {
            var animals = new AnimalRepository(context);
            await animals.AddAsync(wolf);
            await animals.AddAsync(fox);
            var reports = new SightingReportRepository(context);
            await reports.AddAsync(TestData.Report(wolf.Id));
            await reports.AddAsync(TestData.Report(wolf.Id));
            await reports.AddAsync(TestData.Report(fox.Id));
        }

        await using var read = Database.CreateContext();
        var rows = await new StatsRepository(read).GetReportsBySpeciesAsync();

        Assert.That(rows, Is.EqualTo(new[] { ("Wolf", 2), ("Fox", 1) }));
    }

    [Test]
    public async Task Reports_by_month_skip_observations_older_than_the_window()
    {
        var recent = DateTime.UtcNow.AddMinutes(-5);
        var animalId = Guid.NewGuid();
        await using (var context = Database.CreateContext())
        {
            var reports = new SightingReportRepository(context);
            await reports.AddAsync(TestData.Report(animalId, observedAtUtc: recent));
            await reports.AddAsync(TestData.Report(animalId, observedAtUtc: recent));
            await reports.AddAsync(TestData.Report(animalId, observedAtUtc: recent.AddYears(-2)));
        }

        await using var read = Database.CreateContext();
        var rows = await new StatsRepository(read).GetReportsByMonthAsync(12);

        Assert.That(rows, Is.EqualTo(new[] { (recent.Year, recent.Month, 2) }));
    }

    [Test]
    public async Task Rejected_reports_are_not_counted_as_sightings()
    {
        var wolf = TestData.Animal("WOLF-T-9", "Wolf", Species.Wolf);
        var rejected = TestData.Report(wolf.Id);
        rejected.Reject();
        await using (var context = Database.CreateContext())
        {
            await new AnimalRepository(context).AddAsync(wolf);
            await new SightingReportRepository(context).AddAsync(rejected);
        }

        await using var read = Database.CreateContext();
        var stats = new StatsRepository(read);

        Assert.That(await stats.GetReportsBySpeciesAsync(), Is.Empty);
        Assert.That(await stats.GetReportsByMonthAsync(12), Is.Empty);
        Assert.That(await new SightingReportRepository(read).GetLatestObservedAtAsync(wolf.Id), Is.Null);
    }

    [Test]
    public async Task Reports_by_month_cover_whole_calendar_months()
    {
        var now = DateTime.UtcNow;
        var oldest = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
        var animalId = Guid.NewGuid();
        await using (var context = Database.CreateContext())
        {
            var reports = new SightingReportRepository(context);
            await reports.AddAsync(TestData.Report(animalId, observedAtUtc: oldest));
            await reports.AddAsync(TestData.Report(animalId, observedAtUtc: oldest.AddSeconds(-1)));
        }

        await using var read = Database.CreateContext();
        var rows = await new StatsRepository(read).GetReportsByMonthAsync(12);

        Assert.That(rows, Is.EqualTo(new[] { (oldest.Year, oldest.Month, 1) }));
    }
}
