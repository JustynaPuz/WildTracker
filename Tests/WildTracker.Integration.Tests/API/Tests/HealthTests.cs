using System.Net;
using NUnit.Framework;

namespace WildTracker.Integration.Tests.API.Tests;

[TestFixture]
public class HealthTests : ApiTestBase
{
    [Test]
    public async Task Health_endpoint_is_public_and_returns_200()
    {
        var response = await Anonymous.Http.GetAsync("/health");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
    }
}
