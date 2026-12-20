using WildTracker.Domain.Common;
using WildTracker.Domain.Enums;
using WildTracker.Domain.ValueObjects;

namespace WildTracker.Domain.Entities;

public class SightingReport : AuditableEntity
{
    public Guid AnimalId { get; private set; }
    public Guid ReportedByUserId { get; private set; }
    public DateTime ObservedAtUtc { get; private set; }
    public ReportType ReportType { get; private set; }
    public ReportStatus Status { get; private set; }
    public SightingSource Source { get; private set; }
    public LocationDetails Location { get; private set; }
    public string? Description { get; private set; }

    private SightingReport()
    {
        Location = null!;
    }

    public SightingReport(Guid animalId, Guid reportedByUserId, DateTime observedAtUtc, ReportType reportType, SightingSource source, LocationDetails location, string? description = null)
    {
        AnimalId = DomainGuard.RequiredGuid(animalId, nameof(animalId));
        ReportedByUserId = DomainGuard.RequiredGuid(reportedByUserId, nameof(reportedByUserId));
        ObservedAtUtc = DomainGuard.Utc(observedAtUtc);
        ReportType = reportType;
        Source = source;
        Location = location ?? throw new ArgumentNullException(nameof(location));
        Description = DomainGuard.OptionalString(description, nameof(description), 2000);
        Status = ReportStatus.Pending;
    }

    public void UpdateObservation(DateTime observedAtUtc, LocationDetails location, string? description, ReportType reportType, SightingSource source)
    {
        // a reviewed report is a record of what was verified (or rejected), so it can no longer change
        if (Status != ReportStatus.Pending)
            throw new InvalidStateTransitionException(
                $"Cannot edit a report with status '{Status}'. Only Pending reports can be edited.");

        // validate everything first: a rejected update must not leave the report half changed
        var observed       = DomainGuard.Utc(observedAtUtc);
        var newLocation    = location ?? throw new ArgumentNullException(nameof(location));
        var newDescription = DomainGuard.OptionalString(description, nameof(description), 2000);

        ObservedAtUtc = observed;
        Location = newLocation;
        Description = newDescription;
        ReportType = reportType;
        Source = source;
        MarkAsUpdated();
    }

    public void Approve()
    {
        if (Status != ReportStatus.Pending)
            throw new InvalidStateTransitionException(
                $"Cannot approve a report with status '{Status}'. Only Pending reports can be approved.");

        Status = ReportStatus.Verified;
        MarkAsUpdated();
    }

    public void Reject()
    {
        if (Status != ReportStatus.Pending)
            throw new InvalidStateTransitionException(
                $"Cannot reject a report with status '{Status}'. Only Pending reports can be rejected.");

        Status = ReportStatus.Rejected;
        MarkAsUpdated();
    }

    /// <summary>
    /// Report types that need follow-up action (veterinary help, removing a carcass, warning residents).
    /// Only reports of these types are resolved; for other reports verification is the final step.
    /// </summary>
    public static bool TypeRequiresAction(ReportType type) =>
        type is ReportType.Injury or ReportType.Death or ReportType.DangerousBehavior;

    public bool RequiresAction => TypeRequiresAction(ReportType);

    public void Resolve()
    {
        if (Status != ReportStatus.Verified)
            throw new InvalidStateTransitionException(
                $"Cannot resolve a report with status '{Status}'. Only Verified reports can be resolved.");

        if (!RequiresAction)
            throw new InvalidStateTransitionException(
                $"Cannot resolve a report of type '{ReportType}'. Only Injury, Death and DangerousBehavior reports require action.");

        Status = ReportStatus.Resolved;
        MarkAsUpdated();
    }
}