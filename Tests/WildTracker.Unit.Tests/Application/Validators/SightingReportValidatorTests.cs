using NUnit.Framework;
using WildTracker.Application.Validators;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;

namespace WildTracker.Unit.Tests.Application.Validators;

[TestFixture]
public class SightingReportValidatorTests
{
    private CreateSightingReportValidator _createValidator = null!;
    private UpdateSightingReportValidator _updateValidator = null!;

    [SetUp]
    public void SetUp()
    {
        _createValidator = new CreateSightingReportValidator();
        _updateValidator = new UpdateSightingReportValidator();
    }

    [Test]
    public void CreateReport_WithValidRequest_PassesValidation()
    {
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.NewGuid(),
            ObservedAtUtc = DateTime.UtcNow.AddHours(-1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = 19.0
        };

        Assert.That(_createValidator.Validate(request).IsValid, Is.True);
    }

    [Test]
    public void CreateReport_WithEmptyAnimalId_FailsValidation()
    {
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.Empty,
            ObservedAtUtc = DateTime.UtcNow.AddHours(-1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = 19.0
        };
        var result = _createValidator.Validate(request);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.AnimalId)));
    }

    [Test]
    public void CreateReport_WithFutureObservedAt_FailsValidation()
    {
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.NewGuid(),
            ObservedAtUtc = DateTime.UtcNow.AddDays(1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = 19.0
        };
        var result = _createValidator.Validate(request);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.ObservedAtUtc)));
    }

    [TestCase(-91.0)]
    [TestCase(91.0)]
    public void CreateReport_WithLatitudeOutOfRange_FailsValidation(double latitude)
    {
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.NewGuid(),
            ObservedAtUtc = DateTime.UtcNow.AddHours(-1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = latitude,
            Longitude     = 19.0
        };
        var result = _createValidator.Validate(request);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.Latitude)));
    }

    [TestCase(-181.0)]
    [TestCase(181.0)]
    public void CreateReport_WithLongitudeOutOfRange_FailsValidation(double longitude)
    {
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.NewGuid(),
            ObservedAtUtc = DateTime.UtcNow.AddHours(-1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = longitude
        };
        var result = _createValidator.Validate(request);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.Longitude)));
    }

    [Test]
    public void CreateReport_WithRegionExceedingMaxLength_FailsValidation()
    {
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.NewGuid(),
            ObservedAtUtc = DateTime.UtcNow.AddHours(-1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = 19.0,
            Region        = new string('a', 101)
        };
        var result = _createValidator.Validate(request);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.Region)));
    }

    [Test]
    public void CreateReport_WithDescriptionExceedingMaxLength_FailsValidation()
    {
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.NewGuid(),
            ObservedAtUtc = DateTime.UtcNow.AddHours(-1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = 19.0,
            Description   = new string('a', 2001)
        };
        var result = _createValidator.Validate(request);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.PropertyName), Does.Contain(nameof(CreateSightingReportRequest.Description)));
    }

    [Test]
    public void UpdateReport_WithValidRequest_PassesValidation()
    {
        var request = new UpdateSightingReportRequest
        {
            ObservedAtUtc = DateTime.UtcNow.AddHours(-1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = 19.0
        };

        Assert.That(_updateValidator.Validate(request).IsValid, Is.True);
    }

    [Test]
    public void UpdateReport_WithFutureObservedAt_FailsValidation()
    {
        var request = new UpdateSightingReportRequest
        {
            ObservedAtUtc = DateTime.UtcNow.AddDays(1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = 19.0
        };
        var result = _updateValidator.Validate(request);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.PropertyName), Does.Contain(nameof(UpdateSightingReportRequest.ObservedAtUtc)));
    }

    [TestCase(-91.0)]
    [TestCase(91.0)]
    public void UpdateReport_WithLatitudeOutOfRange_FailsValidation(double latitude)
    {
        var request = new UpdateSightingReportRequest
        {
            ObservedAtUtc = DateTime.UtcNow.AddHours(-1),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = latitude,
            Longitude     = 19.0
        };
        var result = _updateValidator.Validate(request);

        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Errors.Select(e => e.PropertyName), Does.Contain(nameof(UpdateSightingReportRequest.Latitude)));
    }
    [Test]
    public void CreateReport_ObservedAtIsComparedWithTheInjectedClock()
    {
        var now       = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var validator = new CreateSightingReportValidator(new FixedTimeProvider(now));

        var past   = ValidCreateRequest(now.AddMinutes(-1));
        var future = ValidCreateRequest(now.AddMinutes(1));

        Assert.Multiple(() =>
        {
            Assert.That(validator.Validate(past).IsValid, Is.True);
            Assert.That(validator.Validate(future).Errors.Select(e => e.PropertyName),
                Does.Contain(nameof(CreateSightingReportRequest.ObservedAtUtc)));
        });
    }

    [Test]
    public void CreateReport_UnspecifiedKindIsTreatedAsUtc()
    {
        var now       = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var validator = new CreateSightingReportValidator(new FixedTimeProvider(now));

        var request = ValidCreateRequest(DateTime.SpecifyKind(now.AddMinutes(-5), DateTimeKind.Unspecified));

        Assert.That(validator.Validate(request).IsValid, Is.True);
    }

    private static CreateSightingReportRequest ValidCreateRequest(DateTime observedAtUtc) => new()
    {
        AnimalId      = Guid.NewGuid(),
        ObservedAtUtc = observedAtUtc,
        ReportType    = ReportType.Sighting,
        Source        = SightingSource.Manual,
        Latitude      = 52.0,
        Longitude     = 19.0,
    };

    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(utcNow, DateTimeKind.Utc));
    }
}
