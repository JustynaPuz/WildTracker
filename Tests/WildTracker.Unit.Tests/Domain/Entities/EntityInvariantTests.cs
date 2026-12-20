using NUnit.Framework;
using WildTracker.Domain.Common;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Domain.ValueObjects;
using WildTracker.Unit.Tests.Builders;

namespace WildTracker.Unit.Tests.Domain.Entities;

/// <summary>
/// Two things the per-method tests do not pin down: a failed operation changes nothing
/// (neither the state nor the "updated" timestamp), and the length limits hold exactly at the boundary.
/// </summary>
[TestFixture]
public class EntityInvariantTests
{
    public enum Transition { Approve, Reject, Resolve }

    private static string Text(int length) => new('a', length);

    private static void Apply(SightingReport report, Transition transition)
    {
        switch (transition)
        {
            case Transition.Approve: report.Approve(); break;
            case Transition.Reject:  report.Reject();  break;
            case Transition.Resolve: report.Resolve(); break;
        }
    }

    private static SightingReport InState(ReportStatus status, ReportType type = ReportType.Injury)
    {
        var report = new SightingReportBuilder().WithReportType(type).Build();
        switch (status)
        {
            case ReportStatus.Rejected: report.Reject(); break;
            case ReportStatus.Verified: report.Approve(); break;
            case ReportStatus.Resolved: report.Approve(); report.Resolve(); break;
        }
        return report;
    }

    // ── a failed transition changes nothing ──────────────────────────────────

    [TestCase(ReportStatus.Pending,  Transition.Resolve)]
    [TestCase(ReportStatus.Verified, Transition.Approve)]
    [TestCase(ReportStatus.Verified, Transition.Reject)]
    [TestCase(ReportStatus.Rejected, Transition.Approve)]
    [TestCase(ReportStatus.Rejected, Transition.Reject)]
    [TestCase(ReportStatus.Rejected, Transition.Resolve)]
    [TestCase(ReportStatus.Resolved, Transition.Approve)]
    [TestCase(ReportStatus.Resolved, Transition.Reject)]
    [TestCase(ReportStatus.Resolved, Transition.Resolve)]
    public void Disallowed_transition_keeps_status_and_timestamp(ReportStatus from, Transition transition)
    {
        var report  = InState(from);
        var updated = report.UpdatedAtUtc;

        Assert.Throws<InvalidStateTransitionException>(() => Apply(report, transition));

        Assert.Multiple(() =>
        {
            Assert.That(report.Status, Is.EqualTo(from));
            Assert.That(report.UpdatedAtUtc, Is.EqualTo(updated));
        });
    }

    [TestCase(ReportType.Sighting)]
    [TestCase(ReportType.Other)]
    public void Resolve_of_a_type_without_follow_up_keeps_verified_status_and_timestamp(ReportType type)
    {
        var report  = InState(ReportStatus.Verified, type);
        var updated = report.UpdatedAtUtc;

        Assert.Throws<InvalidStateTransitionException>(report.Resolve);

        Assert.Multiple(() =>
        {
            Assert.That(report.Status, Is.EqualTo(ReportStatus.Verified));
            Assert.That(report.UpdatedAtUtc, Is.EqualTo(updated));
        });
    }

    [Test]
    public void Successful_transition_sets_the_update_timestamp()
    {
        var report = new SightingReportBuilder().Build();
        Assert.That(report.UpdatedAtUtc, Is.Null, "a new report has not been updated yet");

        report.Approve();

        Assert.That(report.UpdatedAtUtc, Is.Not.Null);
    }

    // ── a failed update changes nothing ──────────────────────────────────────

    private static void AssertReportUnchanged(SightingReport report, DateTime observed, LocationDetails location,
        string? description, ReportType type, SightingSource source, DateTime? updated)
    {
        Assert.Multiple(() =>
        {
            Assert.That(report.ObservedAtUtc, Is.EqualTo(observed));
            Assert.That(report.Location, Is.EqualTo(location));
            Assert.That(report.Description, Is.EqualTo(description));
            Assert.That(report.ReportType, Is.EqualTo(type));
            Assert.That(report.Source, Is.EqualTo(source));
            Assert.That(report.UpdatedAtUtc, Is.EqualTo(updated));
        });
    }

    [Test]
    public void UpdateObservation_with_too_long_description_changes_nothing()
    {
        var location = new LocationDetails(new Coordinates(52.0, 19.0), region: "Mazury");
        var observed = DateTime.UtcNow.AddDays(-2);
        var report   = new SightingReportBuilder()
            .WithObservedAt(observed).WithLocation(location).WithDescription("original")
            .WithReportType(ReportType.Sighting).WithSource(SightingSource.Manual).Build();

        Assert.Throws<ArgumentException>(() => report.UpdateObservation(
            DateTime.UtcNow, new LocationDetails(new Coordinates(10.0, 10.0)), Text(2001), ReportType.Death, SightingSource.Drone));

        AssertReportUnchanged(report, observed, location, "original", ReportType.Sighting, SightingSource.Manual, null);
    }

    [Test]
    public void UpdateObservation_with_null_location_changes_nothing()
    {
        var location = new LocationDetails(new Coordinates(52.0, 19.0));
        var observed = DateTime.UtcNow.AddDays(-2);
        var report   = new SightingReportBuilder().WithObservedAt(observed).WithLocation(location).WithDescription("original").Build();

        Assert.Throws<ArgumentNullException>(() => report.UpdateObservation(
            DateTime.UtcNow, null!, "new", ReportType.Death, SightingSource.Drone));

        AssertReportUnchanged(report, observed, location, "original", ReportType.Sighting, SightingSource.Manual, null);
    }

    [TestCase(ReportStatus.Verified)]
    [TestCase(ReportStatus.Rejected)]
    [TestCase(ReportStatus.Resolved)]
    public void UpdateObservation_of_a_reviewed_report_changes_nothing(ReportStatus status)
    {
        var report   = InState(status);
        var observed = report.ObservedAtUtc;
        var location = report.Location;
        var type     = report.ReportType;
        var updated  = report.UpdatedAtUtc;

        Assert.Throws<InvalidStateTransitionException>(() => report.UpdateObservation(
            DateTime.UtcNow.AddDays(-9), new LocationDetails(new Coordinates(10.0, 10.0)), "new", ReportType.Other, SightingSource.Drone));

        AssertReportUnchanged(report, observed, location, report.Description, type, report.Source, updated);
    }

    [Test]
    public void Animal_UpdateDetails_with_invalid_description_changes_nothing()
    {
        var animal  = new AnimalBuilder().WithName("Original").WithSpecies(Species.Wolf)
            .WithHealthStatus(AnimalHealthStatus.Healthy).WithDescription("original").Build();

        Assert.Throws<ArgumentException>(() =>
            animal.UpdateDetails("Renamed", Species.Bear, AnimalHealthStatus.Injured, Text(1001)));

        Assert.Multiple(() =>
        {
            Assert.That(animal.Name, Is.EqualTo("Original"));
            Assert.That(animal.Species, Is.EqualTo(Species.Wolf));
            Assert.That(animal.HealthStatus, Is.EqualTo(AnimalHealthStatus.Healthy));
            Assert.That(animal.Description, Is.EqualTo("original"));
            Assert.That(animal.UpdatedAtUtc, Is.Null);
        });
    }

    [Test]
    public void Animal_UpdateDetails_with_empty_name_changes_nothing()
    {
        var animal = new AnimalBuilder().WithName("Original").WithDescription("original").Build();

        Assert.Throws<ArgumentException>(() =>
            animal.UpdateDetails("  ", Species.Bear, AnimalHealthStatus.Injured, "new"));

        Assert.Multiple(() =>
        {
            Assert.That(animal.Name, Is.EqualTo("Original"));
            Assert.That(animal.Species, Is.EqualTo(Species.Wolf));
            Assert.That(animal.Description, Is.EqualTo("original"));
        });
    }

    [Test]
    public void ObservationNote_UpdateContent_with_empty_content_keeps_the_old_content()
    {
        var note = new ObservationNoteBuilder().WithContent("original").Build();

        Assert.Throws<ArgumentException>(() => note.UpdateContent(" "));

        Assert.Multiple(() =>
        {
            Assert.That(note.Content, Is.EqualTo("original"));
            Assert.That(note.UpdatedAtUtc, Is.Null);
        });
    }

    // ── exact limits are accepted, one more is not ───────────────────────────

    [Test]
    public void Animal_accepts_values_exactly_at_the_limits()
    {
        var animal = new Animal(Text(50), Text(100), Species.Wolf, AnimalHealthStatus.Healthy, Text(1000));

        Assert.Multiple(() =>
        {
            Assert.That(animal.Identifier, Has.Length.EqualTo(50));
            Assert.That(animal.Name, Has.Length.EqualTo(100));
            Assert.That(animal.Description, Has.Length.EqualTo(1000));
        });
    }

    [Test]
    public void Animal_rejects_values_one_over_the_limits()
    {
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentException>(() => new Animal(Text(51), "n", Species.Wolf, AnimalHealthStatus.Healthy));
            Assert.Throws<ArgumentException>(() => new Animal("i", Text(101), Species.Wolf, AnimalHealthStatus.Healthy));
            Assert.Throws<ArgumentException>(() => new Animal("i", "n", Species.Wolf, AnimalHealthStatus.Healthy, Text(1001)));
        });
    }

    [Test]
    public void Limits_are_measured_after_trimming()
    {
        var animal = new Animal("  " + Text(50) + "  ", "  " + Text(100) + "  ", Species.Wolf, AnimalHealthStatus.Healthy);

        Assert.Multiple(() =>
        {
            Assert.That(animal.Identifier, Has.Length.EqualTo(50));
            Assert.That(animal.Name, Has.Length.EqualTo(100));
        });
    }

    [Test]
    public void SightingReport_accepts_description_of_exactly_2000_characters()
    {
        var report = new SightingReportBuilder().WithDescription(Text(2000)).Build();

        Assert.That(report.Description, Has.Length.EqualTo(2000));
    }

    [Test]
    public void ObservationNote_accepts_content_of_exactly_1000_characters_and_rejects_1001()
    {
        var accepted = new ObservationNoteBuilder().WithContent(Text(1000)).Build();

        Assert.Multiple(() =>
        {
            Assert.That(accepted.Content, Has.Length.EqualTo(1000));
            Assert.Throws<ArgumentException>(() => new ObservationNoteBuilder().WithContent(Text(1001)).Build());
        });
    }

    [Test]
    public void LocationDetails_text_limit_is_100()
    {
        var accepted = new LocationDetails(new Coordinates(52.0, 19.0), Text(100), Text(100));

        Assert.Multiple(() =>
        {
            Assert.That(accepted.Region, Has.Length.EqualTo(100));
            Assert.That(accepted.ForestDistrict, Has.Length.EqualTo(100));
            Assert.Throws<ArgumentException>(() => new LocationDetails(new Coordinates(52.0, 19.0), Text(101)));
            Assert.Throws<ArgumentException>(() => new LocationDetails(new Coordinates(52.0, 19.0), null, Text(101)));
        });
    }

    [TestCase(90.0, 180.0)]
    [TestCase(-90.0, -180.0)]
    public void Coordinates_accept_the_extreme_values(double latitude, double longitude)
    {
        var coordinates = new Coordinates(latitude, longitude);

        Assert.Multiple(() =>
        {
            Assert.That(coordinates.Latitude, Is.EqualTo(latitude));
            Assert.That(coordinates.Longitude, Is.EqualTo(longitude));
        });
    }
}
