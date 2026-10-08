using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Builders;
using WildTracker.Integration.Tests.API.Clients;
using WildTracker.Integration.Tests.API.Data;

namespace WildTracker.Integration.Tests.API;

public abstract class ApiTestBase
{
    protected static ApiTestData Given => TestEnvironment.Given;

    protected static WildTrackerApiClient Anonymous => TestEnvironment.CreateClient();

    /// <summary>Client logged in as the seeded user for <paramref name="role"/>; null = anonymous.</summary>
    protected static Task<WildTrackerApiClient> As(UserRole? role) => TestEnvironment.CreateClientAsync(role);

    protected static WildTrackerApiClient WithToken(string token) => TestEnvironment.CreateClient(token);

    protected static Task<AuthResponseDto> SessionOf(UserRole role) => TestEnvironment.Tokens.SessionAsync(role);

    protected static TestJwtBuilder Jwt() => new(TestEnvironment.Factory.JwtSettings);
}
