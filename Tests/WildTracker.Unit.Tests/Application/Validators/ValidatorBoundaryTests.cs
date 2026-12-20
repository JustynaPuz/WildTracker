using FluentValidation;
using NUnit.Framework;
using WildTracker.Application.Validators;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;

namespace WildTracker.Unit.Tests.Application.Validators;

/// <summary>
/// Every limit is checked on both sides: exactly the limit is accepted, one more is rejected.
/// "Too long fails" alone would not notice a limit that was loosened or tightened by one.
/// </summary>
[TestFixture]
public class ValidatorBoundaryTests
{
    private static readonly DateTime Observed = DateTime.UtcNow.AddHours(-1);

    // ── helper ───────────────────────────────────────────────────────────────

    private static void AssertBoundary<T>(IValidator<T> validator, Func<int, T> build, int max, string property)
    {
        var atLimit  = validator.Validate(build(max));
        var overLimit = validator.Validate(build(max + 1));

        Assert.Multiple(() =>
        {
            Assert.That(atLimit.IsValid, Is.True, $"{property} with {max} characters should be accepted: {string.Join("; ", atLimit.Errors)}");
            Assert.That(overLimit.Errors.Select(e => e.PropertyName), Does.Contain(property),
                $"{property} with {max + 1} characters should be rejected");
        });
    }

    private static string Text(int length) => new('a', length);

    // ── animals ──────────────────────────────────────────────────────────────

    private static CreateAnimalRequest Animal(
        string? identifier = null, string? name = null, string? description = null,
        Species species = Species.Wolf, AnimalHealthStatus health = AnimalHealthStatus.Healthy) => new()
    {
        Identifier   = identifier ?? "WOLF-001",
        Name         = name ?? "Grey Wolf",
        Species      = species,
        HealthStatus = health,
        Description  = description,
    };

    private static UpdateAnimalRequest AnimalUpdate(string? name = null, string? description = null) => new()
    {
        Name         = name ?? "Grey Wolf",
        Species      = Species.Wolf,
        HealthStatus = AnimalHealthStatus.Healthy,
        Description  = description,
    };

    [Test]
    public void CreateAnimal_Identifier_limit_is_50() =>
        AssertBoundary(new CreateAnimalValidator(), n => Animal(identifier: Text(n)), 50, nameof(CreateAnimalRequest.Identifier));

    [Test]
    public void CreateAnimal_Name_limit_is_100() =>
        AssertBoundary(new CreateAnimalValidator(), n => Animal(name: Text(n)), 100, nameof(CreateAnimalRequest.Name));

    [Test]
    public void CreateAnimal_Description_limit_is_1000() =>
        AssertBoundary(new CreateAnimalValidator(), n => Animal(description: Text(n)), 1000, nameof(CreateAnimalRequest.Description));

    [Test]
    public void UpdateAnimal_Name_limit_is_100() =>
        AssertBoundary(new UpdateAnimalValidator(), n => AnimalUpdate(name: Text(n)), 100, nameof(UpdateAnimalRequest.Name));

    [Test]
    public void UpdateAnimal_Description_limit_is_1000() =>
        AssertBoundary(new UpdateAnimalValidator(), n => AnimalUpdate(description: Text(n)), 1000, nameof(UpdateAnimalRequest.Description));

    [Test]
    public void Animal_enums_reject_undefined_numeric_values()
    {
        var species = new CreateAnimalValidator().Validate(Animal(species: (Species)999));
        var health  = new CreateAnimalValidator().Validate(Animal(health: (AnimalHealthStatus)999));

        Assert.Multiple(() =>
        {
            Assert.That(species.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateAnimalRequest.Species)));
            Assert.That(health.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateAnimalRequest.HealthStatus)));
        });
    }

    // ── registration and login ───────────────────────────────────────────────

    private static RegisterRequest Register(string? first = null, string? last = null, string? email = null, string? password = null) => new()
    {
        FirstName = first ?? "Jane",
        LastName  = last ?? "Doe",
        Email     = email ?? "jane@example.com",
        Password  = password ?? "password123",
    };

    [Test]
    public void Register_FirstName_limit_is_100() =>
        AssertBoundary(new RegisterValidator(), n => Register(first: Text(n)), 100, nameof(RegisterRequest.FirstName));

    [Test]
    public void Register_LastName_limit_is_100() =>
        AssertBoundary(new RegisterValidator(), n => Register(last: Text(n)), 100, nameof(RegisterRequest.LastName));

    [Test]
    public void Register_Email_limit_is_200() =>
        // "@b.com" is 6 characters
        AssertBoundary(new RegisterValidator(), n => Register(email: Text(n - 6) + "@b.com"), 200, nameof(RegisterRequest.Email));

    [Test]
    public void Register_Password_maximum_is_100() =>
        AssertBoundary(new RegisterValidator(), n => Register(password: Text(n)), 100, nameof(RegisterRequest.Password));

    [Test]
    public void Register_Password_minimum_is_8()
    {
        var atMinimum = new RegisterValidator().Validate(Register(password: Text(8)));
        var below     = new RegisterValidator().Validate(Register(password: Text(7)));

        Assert.Multiple(() =>
        {
            Assert.That(atMinimum.IsValid, Is.True);
            Assert.That(below.Errors.Select(e => e.PropertyName), Does.Contain(nameof(RegisterRequest.Password)));
        });
    }

    [Test]
    public void Login_Email_limit_is_200() =>
        AssertBoundary(new LoginValidator(), n => new LoginRequest { Email = Text(n - 6) + "@b.com", Password = "x" }, 200, nameof(LoginRequest.Email));

    // ── notes ────────────────────────────────────────────────────────────────

    [Test]
    public void CreateNote_Content_limit_is_1000() =>
        AssertBoundary(new CreateObservationNoteValidator(), n => new CreateObservationNoteRequest { Content = Text(n) }, 1000,
            nameof(CreateObservationNoteRequest.Content));

    [Test]
    public void UpdateNote_Content_limit_is_1000() =>
        AssertBoundary(new UpdateObservationNoteValidator(), n => new UpdateObservationNoteRequest { Content = Text(n) }, 1000,
            nameof(UpdateObservationNoteRequest.Content));

    // ── sighting reports ─────────────────────────────────────────────────────

    private static CreateSightingReportRequest Report(
        double latitude = 52.0, double longitude = 19.0, string? region = null, string? district = null, string? description = null,
        DateTime? observedAt = null, ReportType type = ReportType.Sighting, SightingSource source = SightingSource.Manual) => new()
    {
        AnimalId        = Guid.NewGuid(),
        ObservedAtUtc   = observedAt ?? Observed,
        ReportType      = type,
        Source          = source,
        Latitude        = latitude,
        Longitude       = longitude,
        Region          = region,
        ForestDistrict  = district,
        Description     = description,
    };

    private static UpdateSightingReportRequest ReportUpdate(
        double latitude = 52.0, double longitude = 19.0, string? region = null, string? district = null, string? description = null) => new()
    {
        ObservedAtUtc   = Observed,
        ReportType      = ReportType.Sighting,
        Source          = SightingSource.Manual,
        Latitude        = latitude,
        Longitude       = longitude,
        Region          = region,
        ForestDistrict  = district,
        Description     = description,
    };

    [Test]
    public void CreateReport_Region_limit_is_100() =>
        AssertBoundary(new CreateSightingReportValidator(), n => Report(region: Text(n)), 100, nameof(CreateSightingReportRequest.Region));

    [Test]
    public void CreateReport_ForestDistrict_limit_is_100() =>
        AssertBoundary(new CreateSightingReportValidator(), n => Report(district: Text(n)), 100, nameof(CreateSightingReportRequest.ForestDistrict));

    [Test]
    public void CreateReport_Description_limit_is_2000() =>
        AssertBoundary(new CreateSightingReportValidator(), n => Report(description: Text(n)), 2000, nameof(CreateSightingReportRequest.Description));

    [Test]
    public void UpdateReport_Region_limit_is_100() =>
        AssertBoundary(new UpdateSightingReportValidator(), n => ReportUpdate(region: Text(n)), 100, nameof(UpdateSightingReportRequest.Region));

    [Test]
    public void UpdateReport_ForestDistrict_limit_is_100() =>
        AssertBoundary(new UpdateSightingReportValidator(), n => ReportUpdate(district: Text(n)), 100, nameof(UpdateSightingReportRequest.ForestDistrict));

    [Test]
    public void UpdateReport_Description_limit_is_2000() =>
        AssertBoundary(new UpdateSightingReportValidator(), n => ReportUpdate(description: Text(n)), 2000, nameof(UpdateSightingReportRequest.Description));

    [TestCase(-90.0, true)]
    [TestCase(90.0, true)]
    [TestCase(-90.0001, false)]
    [TestCase(90.0001, false)]
    public void Latitude_range_is_inclusive_90(double latitude, bool valid)
    {
        var create = new CreateSightingReportValidator().Validate(Report(latitude: latitude));
        var update = new UpdateSightingReportValidator().Validate(ReportUpdate(latitude: latitude));

        Assert.Multiple(() =>
        {
            Assert.That(create.IsValid, Is.EqualTo(valid), "create");
            Assert.That(update.IsValid, Is.EqualTo(valid), "update");
        });
    }

    [TestCase(-180.0, true)]
    [TestCase(180.0, true)]
    [TestCase(-180.0001, false)]
    [TestCase(180.0001, false)]
    public void Longitude_range_is_inclusive_180(double longitude, bool valid)
    {
        var create = new CreateSightingReportValidator().Validate(Report(longitude: longitude));
        var update = new UpdateSightingReportValidator().Validate(ReportUpdate(longitude: longitude));

        Assert.Multiple(() =>
        {
            Assert.That(create.IsValid, Is.EqualTo(valid), "create");
            Assert.That(update.IsValid, Is.EqualTo(valid), "update");
        });
    }

    [Test]
    public void Report_enums_reject_undefined_numeric_values()
    {
        var type   = new CreateSightingReportValidator().Validate(Report(type: (ReportType)999));
        var source = new CreateSightingReportValidator().Validate(Report(source: (SightingSource)999));

        Assert.Multiple(() =>
        {
            Assert.That(type.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.ReportType)));
            Assert.That(source.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.Source)));
        });
    }

    [Test]
    public void Report_observation_exactly_at_the_clock_is_accepted_and_one_tick_later_is_not()
    {
        var now       = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var validator = new CreateSightingReportValidator(new FixedClock(now));

        var atNow = validator.Validate(Report(observedAt: now));
        var later = validator.Validate(Report(observedAt: now.AddTicks(1)));

        Assert.Multiple(() =>
        {
            Assert.That(atNow.IsValid, Is.True);
            Assert.That(later.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.ObservedAtUtc)));
        });
    }

    private sealed class FixedClock(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
    }
}
