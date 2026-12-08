using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using WildTracker.Domain.Entities;
using WildTracker.Domain.Enums;
using WildTracker.Domain.Queries;
using WildTracker.Domain.ValueObjects;
using WildTracker.Infrastructure.Persistence.Repositories;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

[TestFixture]
public class SightingReportRepositoryTests : PersistenceTestBase
{
    private static readonly DateTime Day = new(2026, 5, 10, 12, 0, 0, DateTimeKind.Utc);

    private async Task<Animal> AddAnimalAsync(string identifier, string name, Species species = Species.Wolf)
    {
        var animal = TestData.Animal(identifier, name, species);
        await using var context = Database.CreateContext();
        await new AnimalRepository(context).AddAsync(animal);
        return animal;
    }

    private async Task AddReportsAsync(params SightingReport[] reports)
    {
        await using var context = Database.CreateContext();
        var repository = new SightingReportRepository(context);
        foreach (var report in reports)
            await repository.AddAsync(report);
    }

    [Test]
    public async Task Add_then_GetById_maps_the_owned_location_to_columns()
    {
        var location = new LocationDetails(new Coordinates(52.7041, 23.8467), "Podlaskie", "Białowieża", "Near the tower");
        var report = TestData.Report(Guid.NewGuid(), observedAtUtc: Day, location: location, description: "Two adults");
        await AddReportsAsync(report);

        await using var read = Database.CreateContext();
        var loaded = await new SightingReportRepository(read).GetByIdAsync(report.Id);

        Assert.That(loaded, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(loaded!.Location, Is.EqualTo(location));
            Assert.That(loaded.ObservedAtUtc, Is.EqualTo(Day));
            Assert.That(loaded.Status, Is.EqualTo(ReportStatus.Pending));
            Assert.That(loaded.Description, Is.EqualTo("Two adults"));
        });
    }

    [Test]
    public async Task Status_change_is_persisted()
    {
        var report = TestData.Report(Guid.NewGuid());
        await AddReportsAsync(report);

        await using (var context = Database.CreateContext())
        {
            var repository = new SightingReportRepository(context);
            var tracked = await repository.GetByIdAsync(report.Id);
            tracked!.Approve();
            await repository.UpdateAsync(tracked);
        }

        var stored = await Database.ScalarAsync<string>(
            "SELECT \"Status\" FROM \"SightingReports\" WHERE \"Id\" = @id", ("id", report.Id));
        Assert.That(stored, Is.EqualTo("Verified"));
    }

    [Test]
    public async Task Deleting_a_report_deletes_its_notes()
    {
        var report = TestData.Report(Guid.NewGuid());
        await AddReportsAsync(report);
        await using (var context = Database.CreateContext())
        {
            var notes = new ObservationNoteRepository(context);
            await notes.AddAsync(TestData.Note(report.Id, "First"));
            await notes.AddAsync(TestData.Note(report.Id, "Second"));
        }

        await using (var context = Database.CreateContext())
        {
            var repository = new SightingReportRepository(context);
            await repository.DeleteAsync((await repository.GetByIdAsync(report.Id))!);
        }

        var remaining = await Database.ScalarAsync<long>(
            "SELECT COUNT(*) FROM \"ObservationNotes\" WHERE \"SightingReportId\" = @id", ("id", report.Id));
        Assert.That(remaining, Is.EqualTo(0));
    }

    [Test]
    public async Task Search_filters_by_animal_and_status()
    {
        var wolf = await AddAnimalAsync("WOLF-T-1", "Wolf");
        var bear = await AddAnimalAsync("BEAR-T-1", "Bear", Species.Bear);
        var verified = TestData.Report(wolf.Id, observedAtUtc: Day);
        verified.Approve();
        await AddReportsAsync(verified, TestData.Report(wolf.Id, observedAtUtc: Day), TestData.Report(bear.Id, observedAtUtc: Day));

        await using var read = Database.CreateContext();
        var (items, total) = await new SightingReportRepository(read).SearchAsync(
            new SightingReportFilter { AnimalId = wolf.Id, Status = ReportStatus.Verified });

        Assert.Multiple(() =>
        {
            Assert.That(total, Is.EqualTo(1));
            Assert.That(items.Single().Id, Is.EqualTo(verified.Id));
        });
    }

    [Test]
    public async Task Search_by_species_and_animal_name_joins_the_animals_table()
    {
        var wolf = await AddAnimalAsync("WOLF-T-1", "Grey Hunter");
        var bear = await AddAnimalAsync("BEAR-T-1", "Brown Giant", Species.Bear);
        var wolfReport = TestData.Report(wolf.Id, observedAtUtc: Day);
        var bearReport = TestData.Report(bear.Id, observedAtUtc: Day);
        await AddReportsAsync(wolfReport, bearReport);

        await using var read = Database.CreateContext();
        var repository = new SightingReportRepository(read);
        var bySpecies = await repository.SearchAsync(new SightingReportFilter { Species = Species.Bear });
        var byName    = await repository.SearchAsync(new SightingReportFilter { AnimalSearchTerm = "grey" });

        Assert.Multiple(() =>
        {
            Assert.That(bySpecies.Items.Select(r => r.Id), Is.EqualTo(new[] { bearReport.Id }));
            Assert.That(byName.Items.Select(r => r.Id), Is.EqualTo(new[] { wolfReport.Id }));
        });
    }

    [Test]
    public async Task Search_date_range_includes_both_boundaries()
    {
        var animalId = Guid.NewGuid();
        var before = TestData.Report(animalId, observedAtUtc: Day.AddDays(-1));
        var from   = TestData.Report(animalId, observedAtUtc: Day);
        var to     = TestData.Report(animalId, observedAtUtc: Day.AddDays(2));
        var after  = TestData.Report(animalId, observedAtUtc: Day.AddDays(3));
        await AddReportsAsync(before, from, to, after);

        await using var read = Database.CreateContext();
        var (items, total) = await new SightingReportRepository(read).SearchAsync(
            new SightingReportFilter { From = Day, To = Day.AddDays(2) });

        Assert.Multiple(() =>
        {
            Assert.That(total, Is.EqualTo(2));
            Assert.That(items.Select(r => r.Id), Is.EquivalentTo(new[] { from.Id, to.Id }));
        });
    }

    [Test]
    public async Task Search_returns_newest_observations_first_and_pages_them()
    {
        var animalId = Guid.NewGuid();
        var reports = Enumerable.Range(0, 5)
            .Select(i => TestData.Report(animalId, observedAtUtc: Day.AddHours(i)))
            .ToArray();
        await AddReportsAsync(reports);

        await using var read = Database.CreateContext();
        var (items, total) = await new SightingReportRepository(read).SearchAsync(
            new SightingReportFilter { Page = 2, PageSize = 2 });

        Assert.Multiple(() =>
        {
            Assert.That(total, Is.EqualTo(5));
            Assert.That(items.Select(r => r.Id), Is.EqualTo(new[] { reports[2].Id, reports[1].Id }));
        });
    }

    [Test]
    public async Task Second_review_of_a_report_read_before_the_first_one_was_saved_fails()
    {
        var report = TestData.Report(Guid.NewGuid());
        await AddReportsAsync(report);

        await using var firstContext = Database.CreateContext();
        await using var secondContext = Database.CreateContext();
        var first = new SightingReportRepository(firstContext);
        var second = new SightingReportRepository(secondContext);
        var seenByFirst = await first.GetByIdAsync(report.Id);
        var seenBySecond = await second.GetByIdAsync(report.Id);

        seenByFirst!.Approve();
        await first.UpdateAsync(seenByFirst);
        seenBySecond!.Reject();

        Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => second.UpdateAsync(seenBySecond));
    }
}
