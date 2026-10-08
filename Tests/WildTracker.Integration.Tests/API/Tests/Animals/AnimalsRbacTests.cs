using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Builders;

namespace WildTracker.Integration.Tests.API.Tests.Animals;

/// <summary>Role matrix for /api/animals. null role = anonymous caller.</summary>
[TestFixture]
public class AnimalsRbacTests : ApiTestBase
{
    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task GetAll(UserRole? role, HttpStatusCode expected)
    {
        var client = await As(role);

        var response = await client.Animals.GetAllAsync();

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Search(UserRole? role, HttpStatusCode expected)
    {
        var client = await As(role);

        var response = await client.Animals.SearchAsync(new AnimalSearchRequest());

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Get(UserRole? role, HttpStatusCode expected)
    {
        var animal = await Given.AnimalAsync();
        var client = await As(role);

        var response = await client.Animals.GetAsync(animal.Id);

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Movement(UserRole? role, HttpStatusCode expected)
    {
        var animal = await Given.AnimalAsync();
        var client = await As(role);

        var response = await client.Animals.GetMovementAsync(animal.Id);

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Created)]
    [TestCase(UserRole.Admin,  HttpStatusCode.Created)]
    public async Task Create(UserRole? role, HttpStatusCode expected)
    {
        var client = await As(role);

        var response = await client.Animals.CreateAsync(new CreateAnimalRequestBuilder().Build());

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Update(UserRole? role, HttpStatusCode expected)
    {
        var animal = await Given.AnimalAsync();
        var client = await As(role);

        var response = await client.Animals.UpdateAsync(animal.Id, new UpdateAnimalRequest
        {
            Name         = "Renamed",
            Species      = animal.Species,
            HealthStatus = animal.HealthStatus,
        });

        ApiAssert.Status(response, expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Admin,  HttpStatusCode.NoContent)]
    public async Task Delete(UserRole? role, HttpStatusCode expected)
    {
        var animal = await Given.AnimalAsync();
        var client = await As(role);

        var response = await client.Animals.DeleteAsync(animal.Id);

        ApiAssert.Status(response, expected);
    }

    [Test]
    public async Task Forbidden_update_leaves_animal_unchanged()
    {
        var animal = await Given.AnimalAsync();
        var viewer = await As(UserRole.Viewer);

        await viewer.Animals.UpdateAsync(animal.Id, new UpdateAnimalRequest
        {
            Name         = "Hijacked",
            Species      = animal.Species,
            HealthStatus = animal.HealthStatus,
        });

        Assert.That((await viewer.Animals.GetAsync(animal.Id)).Body.Name, Is.EqualTo(animal.Name));
    }
}
