using System.Net;
using NUnit.Framework;
using WildTracker.Contracts.Requests;
using WildTracker.Domain.Enums;
using WildTracker.Integration.Tests.API.Assertions;

namespace WildTracker.Integration.Tests.API.Tests.Notes;

/// <summary>/api/reports/{reportId}/notes — a note is only reachable through the report it belongs to.</summary>
[TestFixture]
public class NotesTests : ApiTestBase
{
    private static CreateObservationNoteRequest NewNote(string content = "Tracks found near the stream") =>
        new() { Content = content };

    private static UpdateObservationNoteRequest EditNote(string content) =>
        new() { Content = content };

    // ── RBAC ─────────────────────────────────────────────────────────────────

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac_list(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync();
        var client = await As(role);

        ApiAssert.Status(await client.Notes.GetByReportAsync(report.Id), expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.OK)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac_get(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync();
        var note   = await Given.NoteAsync(report.Id);
        var client = await As(role);

        ApiAssert.Status(await client.Notes.GetAsync(report.Id, note.Id), expected);
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Created)]
    [TestCase(UserRole.Admin,  HttpStatusCode.Created)]
    public async Task Rbac_create(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync();
        var client = await As(role);
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await client.Notes.CreateAsync(report.Id, NewNote()), expected);

        var stored = (await admin.Notes.GetByReportAsync(report.Id)).Body.Items;
        Assert.That(stored, Has.Count.EqualTo(ApiAssert.IsSuccess(expected) ? 1 : 0),
            "an allowed caller adds the note, a forbidden one must not");
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.OK)]
    [TestCase(UserRole.Admin,  HttpStatusCode.OK)]
    public async Task Rbac_update(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync();
        var note   = await Given.NoteAsync(report.Id);
        var client = await As(role);
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await client.Notes.UpdateAsync(report.Id, note.Id, EditNote("Edited")), expected);

        Assert.That((await admin.Notes.GetAsync(report.Id, note.Id)).Body.Content,
            Is.EqualTo(ApiAssert.IsSuccess(expected) ? "Edited" : note.Content));
    }

    [TestCase(null,            HttpStatusCode.Unauthorized)]
    [TestCase(UserRole.Viewer, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Ranger, HttpStatusCode.Forbidden)]
    [TestCase(UserRole.Admin,  HttpStatusCode.NoContent)]
    public async Task Rbac_delete(UserRole? role, HttpStatusCode expected)
    {
        var report = await Given.ReportAsync();
        var note   = await Given.NoteAsync(report.Id);
        var client = await As(role);
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await client.Notes.DeleteAsync(report.Id, note.Id), expected);

        ApiAssert.Status(await admin.Notes.GetAsync(report.Id, note.Id),
            ApiAssert.IsSuccess(expected) ? HttpStatusCode.NotFound : HttpStatusCode.OK);
    }

    // ── Create ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Create_returns_201_with_author_location_and_links()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);
        var me     = (await SessionOf(UserRole.Ranger)).User;

        var response = await ranger.Notes.CreateAsync(report.Id, NewNote("Fresh scat, ~2 days old"));

        ApiAssert.Status(response, HttpStatusCode.Created);
        var note = response.Body;
        Assert.Multiple(() =>
        {
            Assert.That(note.Content, Is.EqualTo("Fresh scat, ~2 days old"));
            Assert.That(note.SightingReportId, Is.EqualTo(report.Id));
            Assert.That(note.AuthorUserId, Is.EqualTo(me.Id));
            Assert.That(note.UpdatedAtUtc, Is.Null);
            Assert.That(response.Location?.AbsolutePath, Is.EqualTo($"/api/reports/{report.Id}/notes/{note.Id}"));
        });
        ApiAssert.HasExactlyLinks(note.Links, "self", "update", "delete", "notes", "report");
    }

    [Test]
    public async Task Create_on_unknown_report_returns_404()
    {
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Notes.CreateAsync(Guid.NewGuid(), NewNote());

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
    }

    [TestCase("")]
    [TestCase("   ")]
    public async Task Create_with_blank_content_returns_validation_error(string content)
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Notes.CreateAsync(report.Id, NewNote(content));

        ApiAssert.ValidationError(response, "Content");
    }

    [Test]
    public async Task Create_with_too_long_content_returns_validation_error()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Notes.CreateAsync(report.Id, NewNote(new string('x', 1001)));

        ApiAssert.ValidationError(response, "Content");
    }

    // ── Read ─────────────────────────────────────────────────────────────────

    [Test]
    public async Task List_returns_only_notes_of_that_report()
    {
        var report = await Given.ReportAsync();
        var other  = await Given.ReportAsync();
        var n1     = await Given.NoteAsync(report.Id, "first");
        var n2     = await Given.NoteAsync(report.Id, "second");
        await Given.NoteAsync(other.Id, "belongs elsewhere");
        var viewer = await As(UserRole.Viewer);

        var notes = (await viewer.Notes.GetByReportAsync(report.Id)).Body.Items;

        Assert.That(notes.Select(n => n.Id), Is.EquivalentTo(new[] { n1.Id, n2.Id }));
    }

    [Test]
    public async Task List_of_report_without_notes_is_empty()
    {
        var report = await Given.ReportAsync();
        var viewer = await As(UserRole.Viewer);

        var notes = (await viewer.Notes.GetByReportAsync(report.Id)).Body.Items;

        Assert.That(notes, Is.Empty);
    }

    [Test]
    public async Task List_of_unknown_report_returns_404()
    {
        var viewer = await As(UserRole.Viewer);

        ApiAssert.Problem(await viewer.Notes.GetByReportAsync(Guid.NewGuid()), HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Get_unknown_note_returns_404()
    {
        var report = await Given.ReportAsync();
        var viewer = await As(UserRole.Viewer);

        ApiAssert.Problem(await viewer.Notes.GetAsync(report.Id, Guid.NewGuid()), HttpStatusCode.NotFound);
    }

    // ── Update ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Update_changes_content_and_sets_updated_at()
    {
        var report = await Given.ReportAsync();
        var note   = await Given.NoteAsync(report.Id, "before");
        var ranger = await As(UserRole.Ranger);

        ApiAssert.Status(await ranger.Notes.UpdateAsync(report.Id, note.Id, EditNote("after")), HttpStatusCode.OK);

        var persisted = (await ranger.Notes.GetAsync(report.Id, note.Id)).Body;
        Assert.Multiple(() =>
        {
            Assert.That(persisted.Content, Is.EqualTo("after"));
            Assert.That(persisted.UpdatedAtUtc, Is.Not.Null);
            Assert.That(persisted.AuthorUserId, Is.EqualTo(note.AuthorUserId));
        });
    }

    [Test]
    public async Task Update_unknown_note_returns_404()
    {
        var report = await Given.ReportAsync();
        var ranger = await As(UserRole.Ranger);

        ApiAssert.Problem(await ranger.Notes.UpdateAsync(report.Id, Guid.NewGuid(), EditNote("x")), HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Update_with_empty_content_returns_validation_error()
    {
        var report = await Given.ReportAsync();
        var note   = await Given.NoteAsync(report.Id);
        var ranger = await As(UserRole.Ranger);

        ApiAssert.ValidationError(await ranger.Notes.UpdateAsync(report.Id, note.Id, EditNote("")), "Content");
    }

    // ── Note must belong to the report in the URL ───────────────────────────

    [Test]
    public async Task Get_note_through_another_report_returns_404()
    {
        var (note, otherReportId) = await NoteAndUnrelatedReportAsync();
        var viewer = await As(UserRole.Viewer);

        ApiAssert.Problem(await viewer.Notes.GetAsync(otherReportId, note.Id), HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Update_note_through_another_report_returns_404_and_keeps_content()
    {
        var (note, otherReportId) = await NoteAndUnrelatedReportAsync();
        var ranger = await As(UserRole.Ranger);

        var response = await ranger.Notes.UpdateAsync(otherReportId, note.Id, EditNote("hijacked"));

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
        Assert.That((await ranger.Notes.GetAsync(note.SightingReportId, note.Id)).Body.Content, Is.EqualTo(note.Content));
    }

    [Test]
    public async Task Delete_note_through_another_report_returns_404_and_keeps_note()
    {
        var (note, otherReportId) = await NoteAndUnrelatedReportAsync();
        var admin = await As(UserRole.Admin);

        var response = await admin.Notes.DeleteAsync(otherReportId, note.Id);

        ApiAssert.Problem(response, HttpStatusCode.NotFound);
        ApiAssert.Status(await admin.Notes.GetAsync(note.SightingReportId, note.Id), HttpStatusCode.OK);
    }

    // ── Delete ───────────────────────────────────────────────────────────────

    [Test]
    public async Task Deleted_note_is_no_longer_found()
    {
        var report = await Given.ReportAsync();
        var note   = await Given.NoteAsync(report.Id);
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await admin.Notes.DeleteAsync(report.Id, note.Id), HttpStatusCode.NoContent);

        ApiAssert.Problem(await admin.Notes.GetAsync(report.Id, note.Id), HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Deleting_a_report_deletes_its_notes_and_only_its_own()
    {
        var report      = await Given.ReportAsync();
        var other       = await Given.ReportAsync();
        var doomed      = await Given.NoteAsync(report.Id, "goes with the report");
        var untouched   = await Given.NoteAsync(other.Id, "belongs to another report");
        var admin       = await As(UserRole.Admin);

        ApiAssert.Status(await admin.Reports.DeleteAsync(report.Id), HttpStatusCode.NoContent);

        ApiAssert.Problem(await admin.Notes.GetAsync(report.Id, doomed.Id), HttpStatusCode.NotFound);
        Assert.That((await admin.Notes.GetByReportAsync(other.Id)).Body.Items.Select(n => n.Id),
            Is.EqualTo(new[] { untouched.Id }));
    }

    [Test]
    public async Task Delete_unknown_note_returns_404()
    {
        var report = await Given.ReportAsync();
        var admin  = await As(UserRole.Admin);

        ApiAssert.Problem(await admin.Notes.DeleteAsync(report.Id, Guid.NewGuid()), HttpStatusCode.NotFound);
    }

    [Test]
    public async Task Deleting_report_deletes_its_notes()
    {
        var report = await Given.ReportAsync();
        var note   = await Given.NoteAsync(report.Id);
        var admin  = await As(UserRole.Admin);

        ApiAssert.Status(await admin.Reports.DeleteAsync(report.Id), HttpStatusCode.NoContent);

        ApiAssert.Problem(await admin.Notes.GetAsync(report.Id, note.Id), HttpStatusCode.NotFound);
    }

    private static async Task<(Contracts.DTOs.ObservationNoteDto Note, Guid OtherReportId)> NoteAndUnrelatedReportAsync()
    {
        var report = await Given.ReportAsync();
        var other  = await Given.ReportAsync();
        var note   = await Given.NoteAsync(report.Id);
        return (note, other.Id);
    }
}
