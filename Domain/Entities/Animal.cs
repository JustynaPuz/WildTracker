using WildTracker.Domain.Common;
using WildTracker.Domain.Enums;

namespace WildTracker.Domain.Entities;

public class Animal : AuditableEntity
{
    public string Identifier { get; private set; }
    public string Name { get; private set; }
    public Species Species { get; private set; }
    public AnimalHealthStatus HealthStatus { get; private set; }
    public string? Description { get; private set; }
    public DateTime? LastSeenAtUtc { get; private set; }

    private Animal()
    {
        Identifier = string.Empty;
        Name = string.Empty;
    }

    public Animal(string identifier, string name, Species species, AnimalHealthStatus healthStatus, string? description = null)
    {
        Identifier = DomainGuard.RequiredString(identifier, nameof(identifier), 50);
        Name = DomainGuard.RequiredString(name, nameof(name), 100);
        Species = species;
        HealthStatus = healthStatus;
        Description = DomainGuard.OptionalString(description, nameof(description), 1000);
    }

    public void UpdateDetails(string name, Species species, AnimalHealthStatus healthStatus, string? description)
    {
        // validate everything first: a rejected update must not leave the animal half changed
        var newName        = DomainGuard.RequiredString(name, nameof(name), 100);
        var newDescription = DomainGuard.OptionalString(description, nameof(description), 1000);

        Name = newName;
        Species = species;
        HealthStatus = healthStatus;
        Description = newDescription;
        MarkAsUpdated();
    }

    // null means no observation is left (e.g. the only report was deleted or rejected)
    public void SetLastSeen(DateTime? seenAtUtc)
    {
        LastSeenAtUtc = seenAtUtc;
        MarkAsUpdated();
    }
}
