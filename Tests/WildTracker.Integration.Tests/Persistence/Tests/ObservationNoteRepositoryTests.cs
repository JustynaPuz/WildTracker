using NUnit.Framework;
using WildTracker.Infrastructure.Persistence.Repositories;
using WildTracker.Integration.Tests.Persistence.Support;

namespace WildTracker.Integration.Tests.Persistence.Tests;

[TestFixture]
public class ObservationNoteRepositoryTests : PersistenceTestBase
{
    [Test]
    public async Task GetByReportId_returns_only_that_report_notes_in_creation_order()
    {
        var report = TestData.Report(Guid.NewGuid());
        var other  = TestData.Report(Guid.NewGuid());
        await using (var context = Database.CreateContext())
        {
            var reports = new SightingReportRepository(context);
            await reports.AddAsync(report);
            await reports.AddAsync(other);
        }

        await using (var context = Database.CreateContext())
        {
            var notes = new ObservationNoteRepository(context);
            foreach (var content in new[] { "First", "Second", "Third" })
            {
                await notes.AddAsync(TestData.Note(report.Id, content));
                await Task.Delay(5); // distinct CreatedAtUtc values
            }
            await notes.AddAsync(TestData.Note(other.Id, "Other report"));
        }

        await using var read = Database.CreateContext();
        var loaded = await new ObservationNoteRepository(read).GetByReportIdAsync(report.Id);

        Assert.That(loaded.Select(n => n.Content), Is.EqualTo(new[] { "First", "Second", "Third" }));
    }

    [Test]
    public async Task Update_persists_new_content()
    {
        var report = TestData.Report(Guid.NewGuid());
        var note = TestData.Note(report.Id, "Before");
        await using (var context = Database.CreateContext())
        {
            await new SightingReportRepository(context).AddAsync(report);
            await new ObservationNoteRepository(context).AddAsync(note);
        }

        await using (var context = Database.CreateContext())
        {
            var notes = new ObservationNoteRepository(context);
            var tracked = await notes.GetByIdAsync(note.Id);
            tracked!.UpdateContent("After");
            await notes.UpdateAsync(tracked);
        }

        await using var read = Database.CreateContext();
        var loaded = await new ObservationNoteRepository(read).GetByIdAsync(note.Id);
        Assert.Multiple(() =>
        {
            Assert.That(loaded!.Content, Is.EqualTo("After"));
            Assert.That(loaded.UpdatedAtUtc, Is.Not.Null);
        });
    }
}
