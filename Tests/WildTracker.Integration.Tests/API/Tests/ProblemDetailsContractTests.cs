using System.Net;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using WildTracker.Application.Interfaces;
using WildTracker.Contracts.DTOs;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;
using WildTracker.Integration.Tests.API.Clients;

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
    public async Task Unhandled_exception_returns_generic_500_problem()
    {
        // fault injection: a separate host where the stats service always blows up
        await using var faulty = TestEnvironment.Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddScoped<IStatsService, ThrowingStatsService>()));
        var http = faulty.CreateClient();
        http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await TestEnvironment.Tokens.TokenAsync(UserRole.Viewer));

        var response = await ApiResponse.FromAsync(await http.GetAsync("api/stats/summary"));

        ApiAssert.Problem(response, HttpStatusCode.InternalServerError);
        Assert.Multiple(() =>
        {
            Assert.That(response.ContentType, Is.EqualTo(ProblemJson));
            Assert.That(response.Problem.Type, Is.EqualTo("https://tools.ietf.org/html/rfc9110#section-15.6.1"));
            Assert.That(response.RawBody, Does.Not.Contain(ThrowingStatsService.SecretMessage), "exception details leaked");
        });
    }

    [Test]
    public async Task Client_error_type_points_at_its_rfc_section()
    {
        var viewer = await As(UserRole.Viewer);

        var response = await viewer.Reports.GetAsync(Guid.NewGuid());

        Assert.That(response.Problem.Type, Is.EqualTo("https://tools.ietf.org/html/rfc9110#section-15.5.5"));
    }

    private sealed class ThrowingStatsService : IStatsService
    {
        public const string SecretMessage = "connection string: Host=db;Password=hunter2";

        public Task<StatsSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default) => throw new InvalidOperationException(SecretMessage);
        public Task<IReadOnlyList<SightingsBySpeciesDto>> GetBySpeciesAsync(CancellationToken cancellationToken = default) => throw new InvalidOperationException(SecretMessage);
        public Task<IReadOnlyList<SightingsByMonthDto>> GetByMonthAsync(int months = 12, CancellationToken cancellationToken = default) => throw new InvalidOperationException(SecretMessage);
    }

    [Test]
    public async Task Validation_error_uses_problem_json_content_type()
    {
        var response = await Anonymous.Auth.LoginAsync(new LoginRequest { Email = "not-an-email", Password = "x" });

        Assert.That(response.ContentType, Is.EqualTo(ProblemJson), $"Response: {response.Describe()}");
    }
}
