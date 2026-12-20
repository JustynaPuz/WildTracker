using NUnit.Framework;
using WildTracker.Domain.Common;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Domain.ValueObjects;
using WildTracker.Unit.Tests.Builders;

namespace WildTracker.Unit.Tests.Domain.Entities;

[TestFixture]
public class SightingReportTests
{
    private const int MaxDescriptionLength = 2000;

    [Test]
    public void Constructor_WithValidData_SetsStatusToPending()
    {
        var report = new SightingReportBuilder().Build();

        Assert.That(report.Status, Is.EqualTo(ReportStatus.Pending));
    }

    [Test]
    public void Constructor_WithEmptyAnimalId_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new SightingReportBuilder().WithAnimalId(Guid.Empty).Build());

        Assert.That(ex!.Message, Does.Contain("Value cannot be empty."));
    }

    [Test]
    public void Constructor_WithEmptyReportedByUserId_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new SightingReportBuilder().WithUserId(Guid.Empty).Build());

        Assert.That(ex!.Message, Does.Contain("Value cannot be empty."));
    }

    [Test]
    public void Constructor_WithNullLocation_Throws()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new SightingReportBuilder().WithLocation(null!).Build());
    }

    [Test]
    public void Constructor_WithDescriptionExceeding2000Chars_Throws()
    {
        var ex = Assert.Throws<ArgumentException>(() =>
            new SightingReportBuilder().WithDescription(new string('x', MaxDescriptionLength + 1)).Build());

        Assert.That(ex!.Message, Does.Contain($"Value cannot exceed {MaxDescriptionLength} characters."));
    }

    [Test]
    public void Approve_WhenPending_SetsStatusToVerified()
    {
        var report = new SightingReportBuilder().Build();

        report.Approve();

        Assert.That(report.Status, Is.EqualTo(ReportStatus.Verified));
    }

    [TestCase(ReportStatus.Rejected)]
    [TestCase(ReportStatus.Verified)]
    [TestCase(ReportStatus.Resolved)]
    public void Approve_WhenNotPending_Throws(ReportStatus initialStatus)
    {
        var report = InState(initialStatus);

        var ex = Assert.Throws<InvalidStateTransitionException>(() => report.Approve());

        Assert.That(ex!.Message, Does.Contain("Cannot approve a report"));
    }

    [Test]
    public void Reject_WhenPending_SetsStatusToRejected()
    {
        var report = new SightingReportBuilder().Build();

        report.Reject();

        Assert.That(report.Status, Is.EqualTo(ReportStatus.Rejected));
    }

    [TestCase(ReportStatus.Verified)]
    [TestCase(ReportStatus.Rejected)]
    [TestCase(ReportStatus.Resolved)]
    public void Reject_WhenNotPending_Throws(ReportStatus initialStatus)
    {
        var report = InState(initialStatus);

        var ex = Assert.Throws<InvalidStateTransitionException>(() => report.Reject());

        Assert.That(ex!.Message, Does.Contain("Cannot reject a report"));
    }

    [Test]
    public void Resolve_WhenVerified_SetsStatusToResolved()
    {
        var report = InState(ReportStatus.Verified);

        report.Resolve();

        Assert.That(report.Status, Is.EqualTo(ReportStatus.Resolved));
    }

    [TestCase(ReportType.Injury)]
    [TestCase(ReportType.Death)]
    [TestCase(ReportType.DangerousBehavior)]
    public void Resolve_WhenVerifiedAndTypeRequiresAction_SetsStatusToResolved(ReportType type)
    {
        var report = InState(ReportStatus.Verified, type);

        report.Resolve();

        Assert.That(report.Status, Is.EqualTo(ReportStatus.Resolved));
    }

    [TestCase(ReportType.Sighting)]
    [TestCase(ReportType.Other)]
    public void Resolve_WhenTypeDoesNotRequireAction_ThrowsAndStaysVerified(ReportType type)
    {
        var report = InState(ReportStatus.Verified, type);

        var ex = Assert.Throws<InvalidStateTransitionException>(() => report.Resolve());

        Assert.Multiple(() =>
        {
            Assert.That(ex!.Message, Does.Contain($"Cannot resolve a report of type '{type}'"));
            Assert.That(report.Status, Is.EqualTo(ReportStatus.Verified));
        });
    }

    [TestCase(ReportType.Sighting, false)]
    [TestCase(ReportType.Injury, true)]
    [TestCase(ReportType.Death, true)]
    [TestCase(ReportType.DangerousBehavior, true)]
    [TestCase(ReportType.Other, false)]
    public void TypeRequiresAction_ReturnsTrueOnlyForTypesThatNeedFollowUp(ReportType type, bool expected)
    {
        var report = new SightingReportBuilder().WithReportType(type).Build();

        Assert.Multiple(() =>
        {
            Assert.That(SightingReport.TypeRequiresAction(type), Is.EqualTo(expected));
            Assert.That(report.RequiresAction, Is.EqualTo(expected));
        });
    }

    [TestCase(ReportStatus.Pending)]
    [TestCase(ReportStatus.Rejected)]
    [TestCase(ReportStatus.Resolved)]
    public void Resolve_WhenNotVerified_Throws(ReportStatus initialStatus)
    {
        var report = InState(initialStatus);

        var ex = Assert.Throws<InvalidStateTransitionException>(() => report.Resolve());

        Assert.That(ex!.Message, Does.Contain("Cannot resolve a report"));
    }

    [Test]
    public void UpdateObservation_WithValidData_UpdatesProperties()
    {
        var report = new SightingReportBuilder().Build();
        var newLocation = new LocationDetails(new Coordinates(48.0, 21.0), region: "Mazury");
        var newTime = DateTime.UtcNow.AddHours(-1);

        report.UpdateObservation(newTime, newLocation, "updated desc", ReportType.Death, SightingSource.Drone);

        Assert.Multiple(() =>
        {
            Assert.That(report.Location, Is.EqualTo(newLocation));
            Assert.That(report.ObservedAtUtc, Is.EqualTo(newTime));
            Assert.That(report.Description, Is.EqualTo("updated desc"));
            Assert.That(report.ReportType, Is.EqualTo(ReportType.Death));
            Assert.That(report.Source, Is.EqualTo(SightingSource.Drone));
        });
    }

    [Test]
    public void UpdateObservation_WithNullLocation_Throws()
    {
        var report = new SightingReportBuilder().Build();

        Assert.Throws<ArgumentNullException>(() =>
            report.UpdateObservation(DateTime.UtcNow, null!, null, ReportType.Sighting, SightingSource.Manual));
    }

    [TestCase(ReportStatus.Verified)]
    [TestCase(ReportStatus.Rejected)]
    [TestCase(ReportStatus.Resolved)]
    public void UpdateObservation_WhenNotPending_Throws(ReportStatus status)
    {
        var report = InState(status);

        var ex = Assert.Throws<InvalidStateTransitionException>(() =>
            report.UpdateObservation(DateTime.UtcNow, new LocationDetails(new Coordinates(48.0, 21.0)), null,
                ReportType.Sighting, SightingSource.Manual));

        Assert.That(ex!.Message, Does.Contain("Cannot edit a report"));
    }

    // an Injury report by default, so that every status (including Resolved) can be reached
    private static SightingReport InState(ReportStatus status, ReportType type = ReportType.Injury)
    {
        var report = new SightingReportBuilder().WithReportType(type).Build();
        switch (status)
        {
            case ReportStatus.Rejected: report.Reject(); break;
            case ReportStatus.Verified: report.Approve(); break;
            case ReportStatus.Resolved:
                report.Approve();
                report.Resolve();
                break;
        }

        return report;
    }

    [Test]
    public void Constructor_WithUnspecifiedKind_TreatsTimestampAsUtc()
    {
        var unspecified = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Unspecified);

        var report = new SightingReportBuilder().WithObservedAt(unspecified).Build();

        Assert.Multiple(() =>
        {
            Assert.That(report.ObservedAtUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(report.ObservedAtUtc.Ticks, Is.EqualTo(unspecified.Ticks));
        });
    }

    [Test]
    public void Constructor_WithLocalKind_ConvertsTimestampToUtc()
    {
        var local = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Local);

        var report = new SightingReportBuilder().WithObservedAt(local).Build();

        Assert.Multiple(() =>
        {
            Assert.That(report.ObservedAtUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(report.ObservedAtUtc, Is.EqualTo(local.ToUniversalTime()));
        });
    }

    [Test]
    public void UpdateObservation_WithUnspecifiedKind_TreatsTimestampAsUtc()
    {
        var report      = new SightingReportBuilder().Build();
        var unspecified = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Unspecified);

        report.UpdateObservation(unspecified, new LocationDetails(new Coordinates(52.0, 19.0)), null,
            ReportType.Sighting, SightingSource.Manual);

        Assert.Multiple(() =>
        {
            Assert.That(report.ObservedAtUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(report.ObservedAtUtc.Ticks, Is.EqualTo(unspecified.Ticks));
        });
    }
}
