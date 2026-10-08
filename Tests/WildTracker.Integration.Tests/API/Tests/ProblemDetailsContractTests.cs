using NUnit.Framework;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;

namespace WildTracker.Integration.Tests.API.Tests;

/// <summary>RFC 9457: error responses are served as application/problem+json.</summary>
[TestFixture]
public class ProblemDetailsContractTests : ApiTestBase
{
    private const string ProblemJson = "application/problem+json";

    [Test]
    public async Task Error_from_exception_middleware_uses_problem_json_content_type()
    {
        var viewer = await As(UserRole.Viewer);

        var response = await viewer.Reports.GetAsync(Guid.NewGuid());

        Assert.That(response.ContentType, Is.EqualTo(ProblemJson), $"Response: {response.Describe()}");
    }

    [Test]
    public async Task Validation_error_uses_problem_json_content_type()
    {
        var response = await Anonymous.Auth.LoginAsync(new LoginRequest { Email = "not-an-email", Password = "x" });

        Assert.That(response.ContentType, Is.EqualTo(ProblemJson), $"Response: {response.Describe()}");
    }
}
