using NUnit.Framework;
using NSubstitute;
using WildTracker.Application.Exceptions;
using WildTracker.Application.Services;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Queries;
using WildTracker.Domain.Repositories;
using WildTracker.Unit.Tests.Builders;
using WildTracker.Unit.Tests.Fakes;

namespace WildTracker.Unit.Tests.Application.Services;

[TestFixture]
public class SightingReportServiceTests
{
    private ISightingReportRepository _reportRepo = null!;
    private IAnimalRepository _animalRepo = null!;
    private PassThroughUnitOfWork _unitOfWork = null!;
    private SightingReportService _service = null!;

    [SetUp]
    public void SetUp()
    {
        _reportRepo = Substitute.For<ISightingReportRepository>();
        _animalRepo = Substitute.For<IAnimalRepository>();
        _unitOfWork = new PassThroughUnitOfWork();
        _service    = new SightingReportService(_reportRepo, _animalRepo, _unitOfWork);
    }

    [Test]
    public void GetByIdAsync_WhenReportNotFound_ThrowsNotFoundException()
    {
        _reportRepo.GetByIdAsync(Arg.Any<Guid>()).Returns((SightingReport?)null);

        Assert.That(
            async () => await _service.GetByIdAsync(Guid.NewGuid()),
            Throws.TypeOf<NotFoundException>());
    }

    [Test]
    public async Task GetByIdAsync_WhenReportFound_ReturnsMappedDto()
    {
        var report = new SightingReportBuilder().Build();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        var result = await _service.GetByIdAsync(report.Id);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.Id, Is.EqualTo(report.Id));
    }

    [Test]
    public async Task SearchAsync_ReturnsMappedPagedResult()
    {
        var report  = new SightingReportBuilder().Build();
        var request = new SightingReportSearchRequest { Page = 1, PageSize = 10 };
        _reportRepo.SearchAsync(Arg.Any<SightingReportFilter>())
                   .Returns((new List<SightingReport> { report }, 1));

        var result = await _service.SearchAsync(request);

        Assert.That(result.Items,      Has.Count.EqualTo(1));
        Assert.That(result.TotalCount, Is.EqualTo(1));
        Assert.That(result.Page,       Is.EqualTo(1));
        Assert.That(result.PageSize,   Is.EqualTo(10));
    }

    [Test]
    public async Task CreateAsync_CreatesReportAndReturnsDto()
    {
        var userId  = Guid.NewGuid();
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.NewGuid(),
            ObservedAtUtc = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
            Latitude      = 52.0,
            Longitude     = 19.0
        };
        _animalRepo.GetByIdAsync(request.AnimalId).Returns(new AnimalBuilder().Build());

        var result = await _service.CreateAsync(request, userId);

        await _reportRepo.Received(1).AddAsync(Arg.Is<SightingReport>(r =>
            r.AnimalId == request.AnimalId
            && r.ReportedByUserId == userId
            && r.Status == ReportStatus.Pending
            && r.ObservedAtUtc == request.ObservedAtUtc
            && r.Location.Coordinates.Latitude == 52.0
            && r.Location.Coordinates.Longitude == 19.0));
        Assert.Multiple(() =>
        {
            Assert.That(result.ReportedByUserId, Is.EqualTo(userId));
            Assert.That(result.ReportType,       Is.EqualTo(ReportType.Sighting));
            Assert.That(result.Status,           Is.EqualTo(ReportStatus.Pending));
        });
    }

    [Test]
    public async Task CreateAsync_WhenAnimalNotFound_ThrowsNotFoundAndDoesNotSave()
    {
        _animalRepo.GetByIdAsync(Arg.Any<Guid>()).Returns((Animal?)null);
        var request = new CreateSightingReportRequest
        {
            AnimalId      = Guid.NewGuid(),
            ObservedAtUtc = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc),
            ReportType    = ReportType.Sighting,
            Source        = SightingSource.Manual,
        };

        Assert.That(
            async () => await _service.CreateAsync(request, Guid.NewGuid()),
            Throws.TypeOf<NotFoundException>());
        await _reportRepo.DidNotReceive().AddAsync(Arg.Any<SightingReport>());
    }

    [Test]
    public void UpdateAsync_WhenReportNotFound_ThrowsNotFoundException()
    {
        _reportRepo.GetByIdAsync(Arg.Any<Guid>()).Returns((SightingReport?)null);

        Assert.That(
            async () => await _service.UpdateAsync(Guid.NewGuid(), new UpdateSightingReportRequest
            {
                ObservedAtUtc = DateTime.UtcNow.AddDays(-1),
                ReportType    = ReportType.Sighting,
                Source        = SightingSource.Manual,
                Latitude      = 52.0,
                Longitude     = 19.0
            }),
            Throws.TypeOf<NotFoundException>());
    }

    [Test]
    public async Task UpdateAsync_WhenReportFound_UpdatesAndReturnsDto()
    {
        var report  = new SightingReportBuilder().Build();
        var request = new UpdateSightingReportRequest
        {
            ObservedAtUtc = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc),
            ReportType    = ReportType.Death,
            Source        = SightingSource.Drone,
            Latitude      = 48.0,
            Longitude     = 21.0,
            Region        = "Tatry"
        };
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        var result = await _service.UpdateAsync(report.Id, request);

        await _reportRepo.Received(1).UpdateAsync(report);
        Assert.Multiple(() =>
        {
            Assert.That(result.Location.Latitude,  Is.EqualTo(48.0));
            Assert.That(result.Location.Longitude, Is.EqualTo(21.0));
            Assert.That(result.Location.Region,    Is.EqualTo("Tatry"));
            Assert.That(result.ReportType,         Is.EqualTo(ReportType.Death));
            Assert.That(result.Source,             Is.EqualTo(SightingSource.Drone));
        });
    }

    [Test]
    public void ApproveAsync_WhenReportNotFound_ThrowsNotFoundException()
    {
        _reportRepo.GetByIdAsync(Arg.Any<Guid>()).Returns((SightingReport?)null);

        Assert.That(
            async () => await _service.ApproveAsync(Guid.NewGuid()),
            Throws.TypeOf<NotFoundException>());
    }

    [Test]
    public async Task ApproveAsync_WhenReportIsPending_ApprovesAndReturnsDto()
    {
        var report = new SightingReportBuilder().Build();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        var result = await _service.ApproveAsync(report.Id);

        await _reportRepo.Received(1).UpdateAsync(report);
        Assert.That(result.Status, Is.EqualTo(ReportStatus.Verified));
    }

    [Test]
    public void ApproveAsync_WhenReportIsNotPending_ThrowsConflictException()
    {
        var report = new SightingReportBuilder().Build();
        report.Reject();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        Assert.That(
            async () => await _service.ApproveAsync(report.Id),
            Throws.TypeOf<ConflictException>());
    }

    [Test]
    public async Task RejectAsync_WhenReportIsPending_RejectsAndReturnsDto()
    {
        var report = new SightingReportBuilder().Build();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        var result = await _service.RejectAsync(report.Id);

        await _reportRepo.Received(1).UpdateAsync(report);
        Assert.That(result.Status, Is.EqualTo(ReportStatus.Rejected));
    }

    [Test]
    public void RejectAsync_WhenReportIsNotPending_ThrowsConflictException()
    {
        var report = new SightingReportBuilder().Build();
        report.Approve();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        Assert.That(
            async () => await _service.RejectAsync(report.Id),
            Throws.TypeOf<ConflictException>());
    }

    [Test]
    public async Task ResolveAsync_WhenReportIsVerified_ResolvesAndReturnsDto()
    {
        var report = new SightingReportBuilder().WithReportType(ReportType.Injury).Build();
        report.Approve();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        var result = await _service.ResolveAsync(report.Id);

        await _reportRepo.Received(1).UpdateAsync(report);
        Assert.That(result.Status, Is.EqualTo(ReportStatus.Resolved));
    }

    [Test]
    public void ResolveAsync_WhenReportTypeDoesNotRequireAction_ThrowsConflictAndDoesNotSave()
    {
        var report = new SightingReportBuilder().WithReportType(ReportType.Sighting).Build();
        report.Approve();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        Assert.That(
            async () => await _service.ResolveAsync(report.Id),
            Throws.TypeOf<ConflictException>());
        _reportRepo.DidNotReceive().UpdateAsync(Arg.Any<SightingReport>());
    }

    [Test]
    public void ResolveAsync_WhenReportIsNotVerified_ThrowsConflictException()
    {
        var report = new SightingReportBuilder().Build();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        Assert.That(
            async () => await _service.ResolveAsync(report.Id),
            Throws.TypeOf<ConflictException>());
    }

    [Test]
    public void DeleteAsync_WhenReportNotFound_ThrowsNotFoundException()
    {
        _reportRepo.GetByIdAsync(Arg.Any<Guid>()).Returns((SightingReport?)null);

        Assert.That(
            async () => await _service.DeleteAsync(Guid.NewGuid()),
            Throws.TypeOf<NotFoundException>());
    }

    [Test]
    public async Task DeleteAsync_WhenReportFound_DeletesReport()
    {
        var report = new SightingReportBuilder().Build();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        await _service.DeleteAsync(report.Id);

        await _reportRepo.Received(1).DeleteAsync(report);
    }

    [Test]
    public async Task CreateAsync_WhenAnimalWasNeverSeen_SetsLastSeenAndSavesAnimal()
    {
        var animal     = new AnimalBuilder().Build();
        var observedAt = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        _animalRepo.GetByIdAsync(animal.Id).Returns(animal);

        await _service.CreateAsync(NewCreateRequest(observedAt, animal.Id), Guid.NewGuid());

        Assert.That(animal.LastSeenAtUtc, Is.EqualTo(observedAt));
        await _animalRepo.Received(1).UpdateAsync(animal);
    }

    [Test]
    public async Task CreateAsync_WhenObservationIsOlderThanLastSeen_KeepsLastSeen()
    {
        var animal   = new AnimalBuilder().Build();
        var lastSeen = new DateTime(2025, 7, 1, 12, 0, 0, DateTimeKind.Utc);
        animal.SetLastSeen(lastSeen);
        _animalRepo.GetByIdAsync(animal.Id).Returns(animal);

        await _service.CreateAsync(NewCreateRequest(lastSeen.AddDays(-10), animal.Id), Guid.NewGuid());

        Assert.That(animal.LastSeenAtUtc, Is.EqualTo(lastSeen));
        await _animalRepo.DidNotReceive().UpdateAsync(Arg.Any<Animal>());
    }

    [Test]
    public async Task UpdateAsync_WhenObservationIsNewerThanLastSeen_UpdatesLastSeen()
    {
        var animal = new AnimalBuilder().Build();
        animal.SetLastSeen(new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var report     = new SightingReportBuilder().WithAnimalId(animal.Id).Build();
        var observedAt = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        _reportRepo.GetByIdAsync(report.Id).Returns(report);
        _animalRepo.GetByIdAsync(animal.Id).Returns(animal);
        _reportRepo.GetLatestObservedAtAsync(animal.Id).Returns(observedAt);

        await _service.UpdateAsync(report.Id, NewUpdateRequest(observedAt));

        Assert.That(animal.LastSeenAtUtc, Is.EqualTo(observedAt));
        await _animalRepo.Received(1).UpdateAsync(animal);
    }

    [Test]
    public async Task UpdateAsync_WhenAnimalNoLongerExists_UpdatesReportOnly()
    {
        var report = new SightingReportBuilder().Build();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);
        _animalRepo.GetByIdAsync(Arg.Any<Guid>()).Returns((Animal?)null);

        await _service.UpdateAsync(report.Id, NewUpdateRequest(new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc)));

        await _reportRepo.Received(1).UpdateAsync(report);
        await _animalRepo.DidNotReceive().UpdateAsync(Arg.Any<Animal>());
    }

    [Test]
    public async Task UpdateAsync_WhenReportIsNotPending_ThrowsConflictAndDoesNotSave()
    {
        var report = new SightingReportBuilder().Build();
        report.Approve();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);

        Assert.That(
            async () => await _service.UpdateAsync(report.Id, NewUpdateRequest(new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc))),
            Throws.TypeOf<ConflictException>());
        await _reportRepo.DidNotReceive().UpdateAsync(Arg.Any<SightingReport>());
    }

    private static CreateSightingReportRequest NewCreateRequest(DateTime observedAt, Guid? animalId = null) => new()
    {
        AnimalId      = animalId ?? Guid.NewGuid(),
        ObservedAtUtc = observedAt,
        ReportType    = ReportType.Sighting,
        Source        = SightingSource.Manual,
        Latitude      = 52.0,
        Longitude     = 19.0
    };

    private static UpdateSightingReportRequest NewUpdateRequest(DateTime observedAt) => new()
    {
        ObservedAtUtc = observedAt,
        ReportType    = ReportType.Sighting,
        Source        = SightingSource.Manual,
        Latitude      = 52.0,
        Longitude     = 19.0
    };

    [Test]
    public async Task DeleteAsync_WhenNoReportIsLeft_ClearsLastSeen()
    {
        var animal = new AnimalBuilder().Build();
        animal.SetLastSeen(new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc));
        var report = new SightingReportBuilder().WithAnimalId(animal.Id).Build();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);
        _animalRepo.GetByIdAsync(animal.Id).Returns(animal);
        _reportRepo.GetLatestObservedAtAsync(animal.Id).Returns((DateTime?)null);

        await _service.DeleteAsync(report.Id);

        Assert.That(animal.LastSeenAtUtc, Is.Null);
        await _animalRepo.Received(1).UpdateAsync(animal);
    }

    [Test]
    public async Task RejectAsync_MovesLastSeenBackToTheRemainingReport()
    {
        var animal = new AnimalBuilder().Build();
        var older  = new DateTime(2025, 5, 1, 12, 0, 0, DateTimeKind.Utc);
        animal.SetLastSeen(older.AddDays(30));
        var report = new SightingReportBuilder().WithAnimalId(animal.Id).Build();
        _reportRepo.GetByIdAsync(report.Id).Returns(report);
        _animalRepo.GetByIdAsync(animal.Id).Returns(animal);
        _reportRepo.GetLatestObservedAtAsync(animal.Id).Returns(older);

        await _service.RejectAsync(report.Id);

        Assert.That(animal.LastSeenAtUtc, Is.EqualTo(older));
    }
}
