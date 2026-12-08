using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Animals;

[TestFixture]
public class AnimalsCrudTests : ApiTestBase
{
    // ── Create ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Create_returns_201_with_body_location_and_links()
    {
        var ranger  = await As(UserRole.Ranger);
        var request = new CreateAnimalRequestBuilder()
            .WithName("Tatra Bear")
            .WithSpecies(Species.Bear)
            .WithHealthStatus(AnimalHealthStatus.Injured)
            .WithDescription("Limping on front-left paw")
            .Build();

        var response = await ranger.Animals.CreateAsync(request);

        ApiAssert.Status(response, HttpStatusCode.Created);
        var created = response.Body;
        Assert.Multiple(() =>
        {
            Assert.That(created.Id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(created.Identifier, Is.EqualTo(request.Identifier));
            Assert.That(created.Name, Is.EqualTo("Tatra Bear"));
            Assert.That(created.Species, Is.EqualTo(Species.Bear));
            Assert.That(created.HealthStatus, Is.EqualTo(AnimalHealthStatus.Injured));
            Assert.That(created.Description, Is.EqualTo("Limping on front-left paw"));
            Assert.That(created.LastSeenAtUtc, Is.Null);
            Assert.That(response.Location?.AbsolutePath, Is.EqualTo($"/api/animals/{created.Id}"));
        });
        ApiAssert.HasExactlyLinks(created.Links, "self", "update", "delete", "movement", "reports");
    }

    [Test]
    public async Task Created_animal_can_be_read_back()
    {
        var created = await Given.AnimalAsync(a => a.WithSpecies(Species.Lynx));
        var viewer  = await As(UserRole.Viewer);

        var fetched = (await viewer.Animals.GetAsync(created.Id)).Body;

        Assert.Multiple(() =>
        {
            Assert.That(fetched.Identifier, Is.EqualTo(created.Identifier));
            Assert.That(fetched.Name, Is.EqualTo(created.Name));
            Assert.That(fetched.Species, Is.EqualTo(Species.Lynx));
            Assert.That(fetched.HealthStatus, Is.EqualTo(created.HealthStatus));
            // Postgres stores microseconds, .NET keeps 100 ns ticks
            Assert.That(fetched.CreatedAtUtc, Is.EqualTo(created.CreatedAtUtc).Within(TimeSpan.FromMilliseconds(1)));
        });
    }

    [Test]
    public async Task Create_with_duplicate_identifier_returns_409()
    {
        var existing = await Given.AnimalAsync();
        var ranger   = await As(UserRole.Ranger);

        var response = await ranger.Animals.CreateAsync(
            new CreateAnimalRequestBuilder().WithIdentifier(existing.Identifier).Build());

        ApiAssert.Problem(response, HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Create_with_empty_identifier_returns_validation_error()
    {
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Animals.CreateAsync(new CreateAnimalRequestBuilder().WithIdentifier("").Build());

        ApiAssert.ValidationError(response, "Identifier");
    }

    [Test]
    public async Task Create_with_too_long_name_returns_validation_error()
    {
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Animals.CreateAsync(
            new CreateAnimalRequestBuilder().WithName(new string('a', 101)).Build());

        ApiAssert.ValidationError(response, "Name");
    }

    [Test]
    public async Task Create_with_unknown_species_value_returns_400()
    {
        var ranger = await As(UserRole.Ranger);
        var body = new
        {
            identifier   = Unique.AnimalIdentifier(),
            name         = "Mystery",
            species      = "Dragon",
            healthStatus = "Healthy",
        };

        var response = await ranger.Animals.CreateRawAsync(body);

        ApiAssert.Problem(response, HttpStatusCode.BadRequest);
    }

    // ── Read ─────────────────────────────────────────────────────────────────

    [Test]
    public async Task Get_unknown_animal_returns_404()
    {
        var viewer = await As(UserRole.Viewer);

        var response = await viewer.Animals.GetAsync(Guid.NewGuid());

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
    }

    [Test]
    public async Task GetAll_includes_newly_created_animal()
    {
        var created = await Given.AnimalAsync();
        var viewer  = await As(UserRole.Viewer);

        var all = (await viewer.Animals.GetAllAsync()).Body;

        Assert.That(all.Items.Select(a => a.Id), Does.Contain(created.Id));
    }

    // ── Update ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Update_changes_details_and_keeps_identifier()
    {
        var animal = await Given.AnimalAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Animals.UpdateAsync(animal.Id, new UpdateAnimalRequest
        {
            Name         = "Updated name",
            Species      = Species.Fox,
            HealthStatus = AnimalHealthStatus.Sick,
            Description  = "Updated description",
        });

        ApiAssert.Status(response, HttpStatusCode.OK);
        var persisted = (await ranger.Animals.GetAsync(animal.Id)).Body;
        Assert.Multiple(() =>
        {
            Assert.That(persisted.Name, Is.EqualTo("Updated name"));
            Assert.That(persisted.Species, Is.EqualTo(Species.Fox));
            Assert.That(persisted.HealthStatus, Is.EqualTo(AnimalHealthStatus.Sick));
            Assert.That(persisted.Description, Is.EqualTo("Updated description"));
            Assert.That(persisted.Identifier, Is.EqualTo(animal.Identifier));
        });
    }

    [Test]
    public async Task Update_unknown_animal_returns_404()
    {
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Animals.UpdateAsync(Guid.NewGuid(), new UpdateAnimalRequest
        {
            Name         = "Ghost",
            Species      = Species.Wolf,
            HealthStatus = AnimalHealthStatus.Healthy,
        });

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Update_with_empty_name_returns_validation_error()
    {
        var animal = await Given.AnimalAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Animals.UpdateAsync(animal.Id, new UpdateAnimalRequest
        {
            Name         = "",
            Species      = animal.Species,
            HealthStatus = animal.HealthStatus,
        });

        ApiAssert.ValidationError(response, "Name");
    }

    // ── Delete ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Deleted_animal_is_no_longer_found()
    {
        var animal = await Given.AnimalAsync();
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await admin.Animals.DeleteAsync(animal.Id), HttpStatusCode.NoContent);

        ApiAssert.Problem(await admin.Animals.GetAsync(animal.Id), HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Animal_with_reports_cannot_be_deleted()
    {
        var report = await Given.ReportAsync();
        var admin  = await As(UserRole.Admin);

        ApiAssert.Problem(await admin.Animals.DeleteAsync(report.AnimalId), HttpStatusCode.Conflict);

        ApiAssert.Status(await admin.Animals.GetAsync(report.AnimalId), HttpStatusCode.OK);
    }

    [Test]
    public async Task Delete_unknown_animal_returns_404()
    {
        var admin = await As(UserRole.Admin);

        var response = await admin.Animals.DeleteAsync(Guid.NewGuid());

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
    }

    // ── Movement ─────────────────────────────────────────────────────────────

    [Test]
    public async Task Movement_lists_reports_of_the_animal()
    {
        var animal = await Given.AnimalAsync();
        var report = await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id).At(49.25, 19.95));
        var viewer = await As(UserRole.Viewer);

        var points = (await viewer.Animals.GetMovementAsync(animal.Id)).Body.Items;

        Assert.That(points, Has.Count.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(points[0].ReportId, Is.EqualTo(report.Id));
            Assert.That(points[0].Latitude, Is.EqualTo(49.25));
            Assert.That(points[0].Longitude, Is.EqualTo(19.95));
        });
    }

    [Test]
    public async Task Movement_of_unknown_animal_returns_404()
    {
        var viewer = await As(UserRole.Viewer);

        var response = await viewer.Animals.GetMovementAsync(Guid.NewGuid());

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Create_with_identifier_differing_only_by_surrounding_spaces_returns_409()
    {
        var existing = await Given.AnimalAsync();
        var ranger   = await As(UserRole.Ranger);

        var response = await ranger.Animals.CreateAsync(
            new CreateAnimalRequestBuilder().WithIdentifier($"  {existing.Identifier}  ").Build());

        ApiAssert.Problem(response, HttpStatusCode.Conflict);
    }

    [Test]
    public async Task Rejected_report_leaves_the_trail_and_last_seen()
    {
        var animal = await Given.AnimalAsync();
        var report = await Given.ReportAsync(configure: r => r.ForAnimal(animal.Id));
        var admin = await As(UserRole.Admin);

        await admin.Reports.RejectAsync(report.Id);

        var points = (await admin.Animals.GetMovementAsync(animal.Id)).Body.Items;
        var after = (await admin.Animals.GetAsync(animal.Id)).Body;
        Assert.Multiple(() =>
        {
            Assert.That(points, Is.Empty);
            Assert.That(after.LastSeenAtUtc, Is.Null);
        });
    }
}
