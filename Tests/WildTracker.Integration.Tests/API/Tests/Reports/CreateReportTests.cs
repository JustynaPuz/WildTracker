using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using NUnit.Framework;
using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;
using WildTracker.Integration.Tests.API.Clients;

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

    [Test]
    public async Task Creating_report_moves_last_seen_of_the_animal_forward_only()
    {
        var animal = await Given.AnimalAsync();
        var ranger = await As(UserRole.Ranger);
        var newer  = new DateTime(2025, 6, 10, 12, 0, 0, DateTimeKind.Utc);
        var older  = newer.AddDays(-5);

        ApiAssert.Status(await ranger.Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).ObservedAt(newer).Build()), HttpStatusCode.Created);
        var afterNewer = (await ranger.Animals.GetAsync(animal.Id)).Body;

        ApiAssert.Status(await ranger.Reports.CreateAsync(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).ObservedAt(older).Build()), HttpStatusCode.Created);
        var afterOlder = (await ranger.Animals.GetAsync(animal.Id)).Body;

        Assert.Multiple(() =>
        {
            Assert.That(afterNewer.LastSeenAtUtc, Is.EqualTo(newer).Within(TimeSpan.FromMilliseconds(1)));
            Assert.That(afterOlder.LastSeenAtUtc, Is.EqualTo(newer).Within(TimeSpan.FromMilliseconds(1)),
                "an older observation must not move LastSeen back");
        });
    }

    [Test]
    public async Task Observation_time_without_offset_is_accepted_as_utc()
    {
        var animal = await Given.AnimalAsync();
        var ranger = await As(UserRole.Ranger);
        var body   = JsonSerializer.SerializeToNode(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).Build(), JsonDefaults.Options)!;
        body["observedAtUtc"] = "2025-06-01T12:00:00";

        var response = await ApiResponse<SightingReportDto>.FromAsync(
            await ranger.Http.PostAsJsonAsync("api/reports", body, JsonDefaults.Options));

        ApiAssert.Status(response, HttpStatusCode.Created);
        Assert.That(response.Body.ObservedAtUtc,
            Is.EqualTo(new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc)));
    }

    [TestCase("latitude")]
    [TestCase("longitude")]
    public async Task Report_without_a_coordinate_is_rejected(string property)
    {
        var animal = await Given.AnimalAsync();
        var ranger = await As(UserRole.Ranger);
        var body   = JsonSerializer.SerializeToNode(
            new CreateSightingReportRequestBuilder().ForAnimal(animal.Id).Build(), JsonDefaults.Options)!;
        Assert.That(body.AsObject().Remove(property), Is.True);

        var response = await ranger.Http.PostAsJsonAsync("api/reports", body, JsonDefaults.Options);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }
}
