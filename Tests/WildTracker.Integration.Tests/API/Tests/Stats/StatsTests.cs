using System.Net;
using NUnit.Framework;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Domain.ValueObjects;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;
using WildTracker.Integration.Tests.API.Factory;

namespace WildTracker.Integration.Tests.API.Tests.Stats;

/// <summary>
/// Stats aggregate the whole database, so these tests run against their own database (IsolatedApi),
/// wiped before every test, and assert exact numbers.
/// </summary>
[TestFixture]
public class StatsTests
{
    private IsolatedApi _api = null!;

    [OneTimeSetUp]
    public async Task CreateDatabaseAsync() => _api = await IsolatedApi.CreateAsync("wildtracker_stats");

    [OneTimeTearDown]
    public async Task DisposeAsync() => await _api.DisposeAsync();

    [SetUp]
    public Task ResetAsync() => _api.ResetAsync();

    // ── RBAC: any authenticated role ────────────────────────────────────────

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac(UserRole? role, HttpStatusCode expected)
    {
        var client = _api.ClientAs(role);

        var summary   = await client.Stats.GetSummaryAsync();
        var bySpecies = await client.Stats.GetBySpeciesAsync();
        var byMonth   = await client.Stats.GetByMonthAsync();

        Assert.Multiple(() =>
        {
            ApiAssert.Status(summary, expected);
            ApiAssert.Status(bySpecies, expected);
            ApiAssert.Status(byMonth, expected);
        });
    }

    // ── Summary ──────────────────────────────────────────────────────────────

    [Test]
    public async Task Summary_of_empty_database_is_all_zeros()
    {
        var summary = (await Viewer.Stats.GetSummaryAsync()).Body;

        Assert.Multiple(() =>
        {
            Assert.That(summary.TotalAnimals, Is.Zero);
            Assert.That(summary.TotalReports, Is.Zero);
            Assert.That(summary.TotalNotes, Is.Zero);
            Assert.That(summary.TotalUsers, Is.Zero);
        });
    }

    [Test]
    public async Task Summary_counts_every_entity_and_report_status()
    {
        var wolf = NewAnimal(Species.Wolf);
        var bear = NewAnimal(Species.Bear);
        // every report and note points to an existing user, so the user count is exactly these two
        var reporter = NewUser();
        var author   = NewUser();
        var reports = new[]
        {
            NewReport(wolf.Id, ReportStatus.Pending,  reporterId: reporter.Id),
            NewReport(wolf.Id, ReportStatus.Pending,  reporterId: reporter.Id),
            NewReport(wolf.Id, ReportStatus.Verified, reporterId: reporter.Id),
            NewReport(bear.Id, ReportStatus.Rejected, reporterId: reporter.Id),
            NewReport(bear.Id, ReportStatus.Resolved, reporterId: reporter.Id),
        };
        await _api.SeedAsync(db =>
        {
            db.Animals.AddRange(wolf, bear, NewAnimal(Species.Lynx));
            db.SightingReports.AddRange(reports);
            db.ObservationNotes.AddRange(
                NewNote(reports[0].Id, author.Id), NewNote(reports[0].Id, author.Id), NewNote(reports[3].Id, author.Id));
            db.Users.AddRange(reporter, author);
        });

        var summary = (await Viewer.Stats.GetSummaryAsync()).Body;

        Assert.Multiple(() =>
        {
            Assert.That(summary.TotalAnimals, Is.EqualTo(3));
            Assert.That(summary.PendingReports, Is.EqualTo(2));
            Assert.That(summary.VerifiedReports, Is.EqualTo(1));
            Assert.That(summary.RejectedReports, Is.EqualTo(1));
            Assert.That(summary.ResolvedReports, Is.EqualTo(1));
            Assert.That(summary.TotalReports, Is.EqualTo(5));
            Assert.That(summary.TotalNotes, Is.EqualTo(3));
            Assert.That(summary.TotalUsers, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Summary_links_to_the_other_stats()
    {
        var summary = (await Viewer.Stats.GetSummaryAsync()).Body;

        ApiAssert.HasExactlyLinks(summary.Links, "self", "by-species", "by-month");
    }

    // ── By species ───────────────────────────────────────────────────────────

    [Test]
    public async Task By_species_counts_reports_per_species_most_frequent_first()
    {
        var wolf1 = NewAnimal(Species.Wolf);
        var wolf2 = NewAnimal(Species.Wolf);
        var bear  = NewAnimal(Species.Bear);
        await _api.SeedAsync(db =>
        {
            db.Animals.AddRange(wolf1, wolf2, bear, NewAnimal(Species.Lynx)); // lynx has no reports
            db.SightingReports.AddRange(
                NewReport(wolf1.Id), NewReport(wolf1.Id), NewReport(wolf2.Id),
                NewReport(bear.Id));
        });

        var rows = (await Viewer.Stats.GetBySpeciesAsync()).Body.Items;

        Assert.That(rows.Select(r => (r.Species, r.Count)), Is.EqualTo(new[] { ("Wolf", 3), ("Bear", 1) }));
    }

    [Test]
    public async Task By_species_of_empty_database_is_empty()
    {
        var rows = (await Viewer.Stats.GetBySpeciesAsync()).Body.Items;

        Assert.That(rows, Is.Empty);
    }

    // ── By month ─────────────────────────────────────────────────────────────

    [Test]
    public async Task By_month_groups_last_12_months_oldest_first()
    {
        var now = DateTime.UtcNow;
        DateTime[] inWindow  = [now.AddHours(-1), now.AddHours(-2), now.AddMonths(-2), now.AddMonths(-11)];
        DateTime[] outWindow = [now.AddMonths(-14), now.AddMonths(-25)];
        await SeedReportsObservedAtAsync([.. inWindow, .. outWindow]);

        var rows = (await Viewer.Stats.GetByMonthAsync()).Body.Items;

        Assert.That(rows.Select(r => (r.Year, r.Month, r.Count)), Is.EqualTo(ExpectedMonths(inWindow)));
    }

    [Test]
    public async Task By_month_respects_months_parameter()
    {
        var now = DateTime.UtcNow;
        DateTime[] inWindow = [now.AddMonths(-1), now.AddMonths(-2)];
        await SeedReportsObservedAtAsync([.. inWindow, now.AddMonths(-4)]);

        var rows = (await Viewer.Stats.GetByMonthAsync(months: 3)).Body.Items;

        Assert.That(rows.Select(r => (r.Year, r.Month, r.Count)), Is.EqualTo(ExpectedMonths(inWindow)));
    }

    [Test]
    public async Task By_month_window_is_at_least_1_month()
    {
        var now = DateTime.UtcNow;
        var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        await SeedReportsObservedAtAsync([monthStart, monthStart.AddSeconds(-1)]);

        var rows = (await Viewer.Stats.GetByMonthAsync(months: 0)).Body.Items;

        Assert.That(rows.Sum(r => r.Count), Is.EqualTo(1), "months=0 should behave like months=1");
    }

    [Test]
    public async Task By_month_window_is_at_most_36_months()
    {
        var now = DateTime.UtcNow;
        await SeedReportsObservedAtAsync([now.AddMonths(-30), now.AddMonths(-40)]);

        var rows = (await Viewer.Stats.GetByMonthAsync(months: 100)).Body.Items;

        Assert.That(rows.Sum(r => r.Count), Is.EqualTo(1), "months=100 should behave like months=36");
    }

    // ── helpers ──────────────────────────────────────────────────────────────

    private Clients.WildTrackerApiClient Viewer => _api.ClientAs(UserRole.Viewer);

    private static IEnumerable<(int, int, int)> ExpectedMonths(IEnumerable<DateTime> dates) =>
        dates.GroupBy(d => (d.Year, d.Month))
             .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
             .Select(g => (g.Key.Year, g.Key.Month, g.Count()));

    private Task SeedReportsObservedAtAsync(IEnumerable<DateTime> dates)
    {
        var animal = NewAnimal(Species.Deer);
        return _api.SeedAsync(db =>
        {
            db.Animals.Add(animal);
            db.SightingReports.AddRange(dates.Select(d => NewReport(animal.Id, observedAtUtc: d)));
        });
    }

    private static Animal NewAnimal(Species species) =>
        new(Unique.AnimalIdentifier("STATS"), $"Stats {species}", species, AnimalHealthStatus.Healthy);

    private static SightingReport NewReport(
        Guid animalId, ReportStatus status = ReportStatus.Pending, DateTime? observedAtUtc = null, Guid? reporterId = null)
    {
        var report = new SightingReport(
            animalId, reporterId ?? Guid.NewGuid(), observedAtUtc ?? DateTime.UtcNow.AddHours(-1),
            status == ReportStatus.Resolved ? ReportType.Injury : ReportType.Sighting, SightingSource.Manual,
            new LocationDetails(new Coordinates(52.7, 23.9)));

        switch (status)
        {
            case ReportStatus.Verified: report.Approve(); break;
            case ReportStatus.Rejected: report.Reject(); break;
            case ReportStatus.Resolved: report.Approve(); report.Resolve(); break;
        }
        return report;
    }

    private static ObservationNote NewNote(Guid reportId, Guid authorId) => new(reportId, authorId, "Stats note");

    private static AppUser NewUser() => new("Stats", "User", Unique.Email(), "not-a-real-hash");
}
