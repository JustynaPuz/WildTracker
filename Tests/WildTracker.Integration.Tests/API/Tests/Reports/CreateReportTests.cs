using System.Net;
using NUnit.Framework;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Reports;

[TestFixture]
public class CreateReportTests : ApiTestBase
{
    [Test]
    public async Task Created_report_is_pending_owned_by_caller_and_located_by_header()
    {
        var animal  = await Given.AnimalAsync();
        var ranger  = await As(UserRole.Ranger);
        var me      = (await SessionOf(UserRole.Ranger)).User;
        var request = new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).At(49.2, 20.1).Build();

        var response = await ranger.Reports.CreateAsync(request);

        ApiAssert.Status(response, HttpStatusCode.Created);
        var created = response.Body;
        Assert.Multiple(() =>
        {
            Assert.That(created.Status, Is.EqualTo(ReportStatus.Pending));
            Assert.That(created.AnimalId, Is.EqualTo(animal.Id));
            Assert.That(created.ReportedByUserId, Is.EqualTo(me.Id));
            Assert.That(created.Location.Latitude, Is.EqualTo(49.2));
            Assert.That(created.Location.Longitude, Is.EqualTo(20.1));
            Assert.That(response.Location?.AbsolutePath, Is.EqualTo($"/api/reports/{created.Id}"));
        });
    }

    [TestCase(90.1,   0,      "Latitude")]
    [TestCase(-90.1,  0,      "Latitude")]
    [TestCase(0,      180.1,  "Longitude")]
    [TestCase(0,      -180.1, "Longitude")]
    public async Task Coordinates_out_of_range_are_rejected(double lat, double lon, string field)
    {
        var animal = await Given.AnimalAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).At(lat, lon).Build());

        ApiAssert.ValidationError(response, field);
    }

    [Test]
    public async Task Observation_in_the_future_is_rejected()
    {
        var animal = await Given.AnimalAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).ObservedAt(DateTime.UtcNow.AddDays(1)).Build());

        ApiAssert.ValidationError(response, "ObservedAtUtc");
    }

    [Test]
    public async Task Report_for_unknown_animal_returns_404()
    {
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(Guid.NewGuid()).Build());

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
    }
}
