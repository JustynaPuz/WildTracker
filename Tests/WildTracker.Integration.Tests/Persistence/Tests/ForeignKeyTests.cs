using Microsoft.EntityFrameworkCore;
using Npgsql;
using NUnit.Framework;
using WildTracker.Infrastructure.Persistence.Repositories;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

/// <summary>
/// The database itself refuses rows that point to nothing and deletes of rows that are still referenced.
/// These tests use contexts without the auto-parents helper, so the real constraints are visible.
/// </summary>
[TestFixture]
public class ForeignKeyTests : PersistenceTestBase
{
    [Test]
    public async Task Report_of_a_missing_animal_is_rejected()
    {
        var user = TestData.User();
        await using (var setup = Database.CreateContext(autoParents: false))
            await new AppUserRepository(setup).AddAsync(user);

        await using var context = Database.CreateContext(autoParents: false);
        var ex = Assert.ThrowsAsync<DbUpdateException>(
            () => new SightingReportRepository(context).AddAsync(TestData.Report(Guid.NewGuid(), user.Id)));

        Assert.That(SqlState(ex!), Is.EqualTo(PostgresErrorCodes.ForeignKeyViolation));
    }

    [Test]
    public async Task Report_of_a_missing_user_is_rejected()
    {
        var animal = TestData.Animal();
        await using (var setup = Database.CreateContext(autoParents: false))
            await new AnimalRepository(setup).AddAsync(animal);

        await using var context = Database.CreateContext(autoParents: false);
        var ex = Assert.ThrowsAsync<DbUpdateException>(
            () => new SightingReportRepository(context).AddAsync(TestData.Report(animal.Id, Guid.NewGuid())));

        Assert.That(SqlState(ex!), Is.EqualTo(PostgresErrorCodes.ForeignKeyViolation));
    }

    [Test]
    public async Task Note_of_a_missing_author_is_rejected()
    {
        var animal = TestData.Animal();
        var user   = TestData.User();
        var report = TestData.Report(animal.Id, user.Id);
        await using (var setup = Database.CreateContext(autoParents: false))
        {
            await new AnimalRepository(setup).AddAsync(animal);
            await new AppUserRepository(setup).AddAsync(user);
            await new SightingReportRepository(setup).AddAsync(report);
        }

        await using var context = Database.CreateContext(autoParents: false);
        var ex = Assert.ThrowsAsync<DbUpdateException>(
            () => new ObservationNoteRepository(context).AddAsync(TestData.Note(report.Id)));

        Assert.That(SqlState(ex!), Is.EqualTo(PostgresErrorCodes.ForeignKeyViolation));
    }

    [Test]
    public async Task Animal_with_reports_cannot_be_deleted()
    {
        var animal = TestData.Animal();
        var user   = TestData.User();
        await using (var setup = Database.CreateContext(autoParents: false))
        {
            await new AnimalRepository(setup).AddAsync(animal);
            await new AppUserRepository(setup).AddAsync(user);
            await new SightingReportRepository(setup).AddAsync(TestData.Report(animal.Id, user.Id));
        }

        await using var context = Database.CreateContext(autoParents: false);
        var repository = new AnimalRepository(context);
        var loaded = await repository.GetByIdAsync(animal.Id);
        var ex = Assert.ThrowsAsync<DbUpdateException>(() => repository.DeleteAsync(loaded!));

        Assert.That(SqlState(ex!), Is.EqualTo(PostgresErrorCodes.ForeignKeyViolation));
    }

    [Test]
    public async Task Deleting_a_report_deletes_its_notes()
    {
        var animal = TestData.Animal();
        var user   = TestData.User();
        var report = TestData.Report(animal.Id, user.Id);
        await using (var setup = Database.CreateContext(autoParents: false))
        {
            await new AnimalRepository(setup).AddAsync(animal);
            await new AppUserRepository(setup).AddAsync(user);
            await new SightingReportRepository(setup).AddAsync(report);
            await new ObservationNoteRepository(setup).AddAsync(new(report.Id, user.Id, "Note."));
        }

        await using (var context = Database.CreateContext(autoParents: false))
        {
            var repository = new SightingReportRepository(context);
            await repository.DeleteAsync((await repository.GetByIdAsync(report.Id))!);
        }

        var notes = await Database.ScalarAsync<long>("SELECT COUNT(*) FROM \"ObservationNotes\"");
        Assert.That(notes, Is.Zero);
    }

    private static string? SqlState(DbUpdateException ex) => (ex.InnerException as PostgresException)?.SqlState;
}
