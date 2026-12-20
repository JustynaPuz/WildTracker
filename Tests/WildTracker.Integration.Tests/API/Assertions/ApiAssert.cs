using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.Common;
using WildTracker.Integration.Tests.API.Clients;

namespace WildTracker.Integration.Tests.API.Assertions;

/// <summary>Assertions that print the full response on failure, so a red test explains itself.</summary>
public static class ApiAssert
{
    /// <summary>True for 2xx: the caller was allowed to act, so the operation must have taken effect.</summary>
    public static bool IsSuccess(HttpStatusCode status) => (int)status is >= 200 and < 300;

    public static void Status(ApiResponse response, HttpStatusCode expected) =>
        Assert.That(response.StatusCode, Is.EqualTo(expected), $"Response: {response.Describe()}");

    /// <summary>
    /// Error mapped by ExceptionHandlingMiddleware (404, 409, 401 from services) or [ApiController] validation.
    /// Checks the body shape only; the Content-Type header is covered by ProblemDetailsContractTests.
    /// </summary>
    public static void Problem(ApiResponse response, HttpStatusCode expected)
    {
        Status(response, expected);
        var problem = response.Problem;
        Assert.That(problem.Status, Is.EqualTo((int)expected), $"Response: {response.Describe()}");
        Assert.That(problem.Title, Is.Not.Empty, $"Response: {response.Describe()}");
    }

    public static void ValidationError(ApiResponse response, string field)
    {
        Problem(response, HttpStatusCode.BadRequest);
        Assert.That(response.Problem.ErrorsFor(field), Is.Not.Empty,
            $"Expected a validation error for '{field}'. Response: {response.Describe()}");
    }

    public static void HasExactlyLinks(IEnumerable<Link> links, params string[] expectedRels) =>
        Assert.That(links.Select(l => l.Rel), Is.EquivalentTo(expectedRels));
}
