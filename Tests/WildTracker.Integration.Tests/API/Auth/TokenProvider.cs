using System.Collections.Concurrent;
using WildTracker.Contracts.DTOs;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Clients;
using WildTracker.Integration.Tests.API.Factory;

namespace WildTracker.Integration.Tests.API.Auth;

/// <summary>
/// Logs in each seeded role once per test run through the real /api/auth/login endpoint and caches the result.
/// Thread-safe, so parallel fixtures share the same session per role.
/// </summary>
public sealed class TokenProvider(WildTrackerApiFactory factory)
{
    private readonly ConcurrentDictionary<UserRole, Lazy<Task<AuthResponseDto>>> _sessions = new();

    public Task<AuthResponseDto> SessionAsync(UserRole role) =>
        _sessions.GetOrAdd(role, r => new Lazy<Task<AuthResponseDto>>(() => LoginAsync(r))).Value;

    public async Task<string> TokenAsync(UserRole role) => (await SessionAsync(role)).Token;

    private async Task<AuthResponseDto> LoginAsync(UserRole role)
    {
        var auth     = new AuthClient(factory.CreateClient());
        var response = await auth.LoginAsync(TestUsers.For(role));
        return response.Body;
    }
}
