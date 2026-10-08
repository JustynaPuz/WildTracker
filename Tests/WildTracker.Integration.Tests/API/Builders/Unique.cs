namespace WildTracker.Integration.Tests.API.Builders;

/// <summary>
/// Unique values so tests never collide on shared data (unique Identifier / Email)
/// and can run in parallel without resetting the database.
/// </summary>
public static class Unique
{
    public static string Suffix() => Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();

    public static string AnimalIdentifier(string prefix = "IT") => $"{prefix}-{Suffix()}";

    public static string Email() => $"it-{Suffix().ToLowerInvariant()}@test.wildtracker.pl";
}
