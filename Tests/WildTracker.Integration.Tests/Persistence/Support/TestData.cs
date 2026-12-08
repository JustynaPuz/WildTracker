using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Domain.ValueObjects;

namespace WildTracker.Integration.Tests.Persistence.Support;

/// <summary>Small factory methods for domain entities used as test data.</summary>
internal static class TestData
{
    public static Animal Animal(
        string identifier = "WOLF-T-001",
        string name = "Test Wolf",
        Species species = Species.Wolf,
        AnimalHealthStatus health = AnimalHealthStatus.Healthy,
        string? description = null) =>
        new(identifier, name, species, health, description);

    public static AppUser User(
        string email = "jane.doe@example.com",
        string firstName = "Jane",
        string lastName = "Doe",
        UserRole role = UserRole.Viewer) =>
        new(firstName, lastName, email, "hashed_password", role);

    public static SightingReport Report(
        Guid animalId,
        Guid? userId = null,
        DateTime? observedAtUtc = null,
        LocationDetails? location = null,
        string? description = null) =>
        new(animalId,
            userId ?? Guid.NewGuid(),
            observedAtUtc ?? DateTime.UtcNow,
            ReportType.Sighting,
            SightingSource.Manual,
            location ?? new LocationDetails(new Coordinates(52.70, 23.85)),
            description);

    public static ObservationNote Note(Guid reportId, string content = "Test note.") =>
        new(reportId, Guid.NewGuid(), content);
}
