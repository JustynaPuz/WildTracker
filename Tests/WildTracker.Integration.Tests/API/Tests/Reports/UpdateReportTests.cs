using System.Net;
using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Reports;

[TestFixture]
public class UpdateReportTests : ApiTestBase
{
    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync();
        var client = await As(role);

        var response = await client.Reports.UpdateAsync(report.Id, new UpdateSightingReportRequestBuilder().Build());

        ApiAssert.Status(response, expected);
    }

    [Test]
    public async Task Update_changes_observation_and_is_persisted()
    {
        var report     = await Given.ReportAsync();
        var ranger     = await As(UserRole.Ranger);
        var observedAt = new DateTime(2026, 1, 15, 8, 30, 0, DateTimeKind.Utc);
        var request    = new UpdateSightingReportRequestBuilder()
            .ObservedAt(observedAt)
            .WithReportType(ReportType.Injury)
            .WithSource(SightingSource.Drone)
            .At(50.1, 21.2)
            .WithRegion("Podkarpackie")
            .WithForestDistrict("Bieszczady")
            .WithDescription("Limping, seen from drone")
            .Build();

        ApiAssert.Status(await ranger.Reports.UpdateAsync(report.Id, request), HttpStatusCode.OK);

        var persisted = (await ranger.Reports.GetAsync(report.Id)).Body;
        Assert.Multiple(() =>
        {
            Assert.That(persisted.ObservedAtUtc, Is.EqualTo(observedAt));
            Assert.That(persisted.ReportType, Is.EqualTo(ReportType.Injury));
            Assert.That(persisted.Source, Is.EqualTo(SightingSource.Drone));
            Assert.That(persisted.Location.Latitude, Is.EqualTo(50.1));
            Assert.That(persisted.Location.Longitude, Is.EqualTo(21.2));
            Assert.That(persisted.Location.Region, Is.EqualTo("Podkarpackie"));
            Assert.That(persisted.Location.ForestDistrict, Is.EqualTo("Bieszczady"));
            Assert.That(persisted.Description, Is.EqualTo("Limping, seen from drone"));
        });
    }

    [Test]
    public async Task Update_does_not_change_animal_author_or_status()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        await ranger.Reports.UpdateAsync(report.Id, new UpdateSightingReportRequestBuilder().Build());

        var persisted = (await ranger.Reports.GetAsync(report.Id)).Body;
        Assert.Multiple(() =>
        {
            Assert.That(persisted.AnimalId, Is.EqualTo(report.AnimalId));
            Assert.That(persisted.ReportedByUserId, Is.EqualTo(report.ReportedByUserId));
            Assert.That(persisted.Status, Is.EqualTo(ReportStatus.Pending));
        });
    }

    [TestCase(ReportStatus.Verified)]
    [TestCase(ReportStatus.Rejected)]
    [TestCase(ReportStatus.Resolved)]
    public async Task Reviewed_report_cannot_be_edited(ReportStatus status)
    {
        var report = await Given.ReportAsync(status);
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Reports.UpdateAsync(report.Id,
            new UpdateSightingReportRequestBuilder().At(50.1, 21.2).Build());

        ApiAssert.Problem(response, HttpStatusCode.Conflict);
        var persisted = (await ranger.Reports.GetAsync(report.Id)).Body;
        Assert.That(persisted.Location.Latitude, Is.EqualTo(report.Location.Latitude));
    }

    [Test]
    public async Task Optional_fields_can_be_cleared()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);
        var request = new UpdateSightingReportRequestBuilder()
            .WithRegion(null).WithForestDistrict(null).WithDescription(null)
            .Build();

        await ranger.Reports.UpdateAsync(report.Id, request);

        var persisted = (await ranger.Reports.GetAsync(report.Id)).Body;
        Assert.Multiple(() =>
        {
            Assert.That(persisted.Location.Region, Is.Null);
            Assert.That(persisted.Location.ForestDistrict, Is.Null);
            Assert.That(persisted.Description, Is.Null);
        });
    }

    [Test]
    public async Task Update_unknown_report_returns_404()
    {
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Reports.UpdateAsync(Guid.NewGuid(), new UpdateSightingReportRequestBuilder().Build());

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
    }

    [TestCase(91,  0,    "Latitude")]
    [TestCase(0,   -181, "Longitude")]
    public async Task Coordinates_out_of_range_are_rejected(double lat, double lon, string field)
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Reports.UpdateAsync(report.Id, new UpdateSightingReportRequestBuilder().At(lat, lon).Build());

        ApiAssert.ValidationError(response, field);
    }

    [Test]
    public async Task Observation_in_the_future_is_rejected()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Reports.UpdateAsync(report.Id,
            new UpdateSightingReportRequestBuilder().ObservedAt(DateTime.UtcNow.AddDays(1)).Build());

        ApiAssert.ValidationError(response, "ObservedAtUtc");
    }

    [Test]
    public async Task Too_long_description_is_rejected()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Reports.UpdateAsync(report.Id,
            new UpdateSightingReportRequestBuilder().WithDescription(new string('x', 2001)).Build());

        ApiAssert.ValidationError(response, "Description");
    }

    [Test]
    public async Task Rejected_update_leaves_report_unchanged()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        await ranger.Reports.UpdateAsync(report.Id, new UpdateSightingReportRequestBuilder().At(91, 0).Build());

        var persisted = (await ranger.Reports.GetAsync(report.Id)).Body;
        Assert.That(persisted.Location.Latitude, Is.EqualTo(report.Location.Latitude));
    }
}
