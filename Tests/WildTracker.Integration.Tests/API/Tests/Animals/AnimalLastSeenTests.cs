using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Animals;

/// <summary>
/// Animal.LastSeenAtUtc is derived data: the newest observation among the animal's reports that were not rejected.
/// Every operation that adds, moves, rejects or removes a report must keep it correct, and the movement track
/// must follow the same rule.
/// </summary>
[TestFixture]
public class AnimalLastSeenTests : ApiTestBase
{
    private static readonly DateTime Newest = new(2025, 6, 10, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Middle = Newest.AddDays(-3);
    private static readonly DateTime Oldest = Newest.AddDays(-9);
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(1);

    private static async Task<SightingReportDto> ReportAtAsync(Guid animalId, DateTime observedAt) =>
        (await (await As(UserRole.Admin)).Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(animalId).ObservedAt(observedAt).Build())).Body;

    private static async Task<DateTime?> LastSeenAsync(Guid animalId) =>
        (await (await As(UserRole.Admin)).Animals.GetAsync(animalId)).Body.LastSeenAtUtc;

    private static void AssertLastSeen(DateTime? actual, DateTime? expected)
    {
        if (expected is null) Assert.That(actual, Is.Null);
        else Assert.That(actual, Is.EqualTo(expected).Within(Tolerance));
    }

    // ── update ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Moving_the_only_report_to_another_date_moves_last_seen_with_it()
    {
        var animal = await Given.AnimalAsync();
        var report = await ReportAtAsync(animal.Id, Newest);
        var ranger = await As(UserRole.Ranger);

        ApiAssert.Status(await ranger.Reports.UpdateAsync(report.Id,
            new UpdateSightingReportRequestBuilder().ObservedAt(Oldest).Build()), HttpStatusCode.OK);

        AssertLastSeen(await LastSeenAsync(animal.Id), Oldest);
    }

    [Test]
    public async Task Moving_the_newest_report_before_another_one_falls_back_to_that_one()
    {
        var animal = await Given.AnimalAsync();
        var newest = await ReportAtAsync(animal.Id, Newest);
        await ReportAtAsync(animal.Id, Middle);
        var ranger = await As(UserRole.Ranger);

        await ranger.Reports.UpdateAsync(newest.Id, new UpdateSightingReportRequestBuilder().ObservedAt(Oldest).Build());

        AssertLastSeen(await LastSeenAsync(animal.Id), Middle);
    }

    [Test]
    public async Task Moving_an_older_report_past_the_newest_raises_last_seen()
    {
        var animal = await Given.AnimalAsync();
        await ReportAtAsync(animal.Id, Middle);
        var older  = await ReportAtAsync(animal.Id, Oldest);
        var ranger = await As(UserRole.Ranger);

        await ranger.Reports.UpdateAsync(older.Id, new UpdateSightingReportRequestBuilder().ObservedAt(Newest).Build());

        AssertLastSeen(await LastSeenAsync(animal.Id), Newest);
    }

    // ── status changes ───────────────────────────────────────────────────────

    [Test]
    public async Task Approving_a_report_does_not_change_last_seen()
    {
        var animal = await Given.AnimalAsync();
        var report = await ReportAtAsync(animal.Id, Newest);
        var ranger = await As(UserRole.Ranger);

        await ranger.Reports.ApproveAsync(report.Id);

        AssertLastSeen(await LastSeenAsync(animal.Id), Newest);
    }

    [Test]
    public async Task Rejecting_the_newest_report_falls_back_to_the_previous_one()
    {
        var animal = await Given.AnimalAsync();
        await ReportAtAsync(animal.Id, Middle);
        var newest = await ReportAtAsync(animal.Id, Newest);
        var ranger = await As(UserRole.Ranger);

        await ranger.Reports.RejectAsync(newest.Id);

        AssertLastSeen(await LastSeenAsync(animal.Id), Middle);
    }

    [Test]
    public async Task Rejecting_the_only_report_clears_last_seen()
    {
        var animal = await Given.AnimalAsync();
        var report = await ReportAtAsync(animal.Id, Newest);
        var ranger = await As(UserRole.Ranger);

        await ranger.Reports.RejectAsync(report.Id);

        AssertLastSeen(await LastSeenAsync(animal.Id), null);
    }

    // ── delete ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Deleting_the_newest_report_falls_back_to_the_previous_one()
    {
        var animal = await Given.AnimalAsync();
        await ReportAtAsync(animal.Id, Middle);
        var newest = await ReportAtAsync(animal.Id, Newest);
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await admin.Reports.DeleteAsync(newest.Id), HttpStatusCode.NoContent);

        AssertLastSeen(await LastSeenAsync(animal.Id), Middle);
    }

    [Test]
    public async Task Deleting_an_older_report_leaves_last_seen_alone()
    {
        var animal = await Given.AnimalAsync();
        var older  = await ReportAtAsync(animal.Id, Oldest);
        await ReportAtAsync(animal.Id, Newest);
        var admin  = await As(UserRole.Admin);

        await admin.Reports.DeleteAsync(older.Id);

        AssertLastSeen(await LastSeenAsync(animal.Id), Newest);
    }

    [Test]
    public async Task Deleting_the_only_report_clears_last_seen()
    {
        var animal = await Given.AnimalAsync();
        var report = await ReportAtAsync(animal.Id, Newest);
        var admin  = await As(UserRole.Admin);

        await admin.Reports.DeleteAsync(report.Id);

        AssertLastSeen(await LastSeenAsync(animal.Id), null);
    }

    [Test]
    public async Task Last_seen_of_one_animal_is_not_affected_by_reports_of_another()
    {
        var wolf = await Given.AnimalAsync();
        var bear = await Given.AnimalAsync();
        await ReportAtAsync(wolf.Id, Oldest);
        var bearReport = await ReportAtAsync(bear.Id, Newest);
        var admin = await As(UserRole.Admin);

        await admin.Reports.DeleteAsync(bearReport.Id);

        AssertLastSeen(await LastSeenAsync(wolf.Id), Oldest);
        AssertLastSeen(await LastSeenAsync(bear.Id), null);
    }

    // ── movement track ───────────────────────────────────────────────────────

    [Test]
    public async Task Movement_lists_reports_newest_first_without_rejected_ones()
    {
        var animal   = await Given.AnimalAsync();
        var oldest   = await ReportAtAsync(animal.Id, Oldest);
        var newest   = await ReportAtAsync(animal.Id, Newest);
        var middle   = await ReportAtAsync(animal.Id, Middle);
        var rejected = await ReportAtAsync(animal.Id, Newest.AddDays(-1));
        var ranger   = await As(UserRole.Ranger);
        await ranger.Reports.RejectAsync(rejected.Id);

        var points = (await ranger.Animals.GetMovementAsync(animal.Id)).Body.Items;

        Assert.That(points.Select(p => p.ReportId), Is.EqualTo(new[] { newest.Id, middle.Id, oldest.Id }));
    }

    [Test]
    public async Task Movement_limit_keeps_only_the_newest_points()
    {
        var animal = await Given.AnimalAsync();
        await ReportAtAsync(animal.Id, Oldest);
        var newest = await ReportAtAsync(animal.Id, Newest);
        var middle = await ReportAtAsync(animal.Id, Middle);
        var viewer = await As(UserRole.Viewer);

        var points = (await viewer.Animals.GetMovementAsync(animal.Id, limit: 2)).Body.Items;

        Assert.That(points.Select(p => p.ReportId), Is.EqualTo(new[] { newest.Id, middle.Id }));
    }

    // ── concurrency ──────────────────────────────────────────────────────────

    [Test]
    public async Task Parallel_creates_with_the_same_identifier_produce_one_animal_and_conflicts_never_errors()
    {
        var admin   = await As(UserRole.Admin);
        var request = new CreateAnimalRequestBuilder().Build();

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => admin.Animals.CreateAsync(request)));

        var statuses = responses.Select(r => r.StatusCode).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(statuses.Count(s => s == HttpStatusCode.Created), Is.EqualTo(1), "exactly one create may win");
            Assert.That(statuses.Count(s => s == HttpStatusCode.Conflict), Is.EqualTo(7), "the rest must be 409, never 500");
        });
        var stored = (await admin.Animals.SearchAsync(new AnimalSearchRequest { SearchTerm = request.Identifier })).Body.Items;
        Assert.That(stored, Has.Count.EqualTo(1));
    }
}
