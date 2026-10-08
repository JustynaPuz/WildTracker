using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;

namespace WildTracker.Integration.Tests.API.Auth;

/// <summary>Accounts created by Infrastructure/Persistence/DataSeeder.cs (same as the Playwright credentials).</summary>
public static class TestUsers
{
    public static LoginRequest For(UserRole role) => role switch
    {
        UserRole.Admin  => new() { Email = "admin@wildtracker.pl",  Password = "Admin123!"  },
        UserRole.Ranger => new() { Email = "ranger@wildtracker.pl", Password = "Ranger123!" },
        UserRole.Viewer => new() { Email = "viewer@wildtracker.pl", Password = "Viewer123!" },
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "No seeded user for this role."),
    };
}
