import { test, expect } from "../../../fixtures/fixtures";
import { buildReport } from "../../../factories/reportFactory";
import { buildNoteContent } from "../../../factories/noteFactory";

test.describe('Report notes', () => {

    test('Add a note', async ({ reportsPage, seededReport }) => {
        const content = buildNoteContent();

        await reportsPage.goTo();
        await reportsPage.openNotes(seededReport.report.region);
        await expect(reportsPage.notesPanel()).toContainText('No notes yet.');

        await reportsPage.addNote(content);
        await expect(reportsPage.notesPanel()).toContainText(content);
        await expect(reportsPage.notesPanel()).not.toContainText('No notes yet.');
    });

    test('Edit a note', async ({ reportsPage, seededReport, adminApi }) => {
        const original = buildNoteContent();
        const edited = buildNoteContent();
        await adminApi.addNote(seededReport.reportId, original);

        await reportsPage.goTo();
        await reportsPage.openNotes(seededReport.report.region);
        await reportsPage.editNote(original, edited);

        await expect(reportsPage.notesPanel()).toContainText(edited);
        await expect(reportsPage.notesPanel()).not.toContainText(original);
    });

    test('Delete a note', async ({ reportsPage, seededReport, adminApi }) => {
        const content = buildNoteContent();
        await adminApi.addNote(seededReport.reportId, content);

        await reportsPage.goTo();
        await reportsPage.openNotes(seededReport.report.region);
        await reportsPage.deleteNote(content);

        await expect(reportsPage.notesPanel()).toContainText('No notes yet.');
    });
});

test.describe('Report notes as Viewer', () => {
    test.use({ role: 'Viewer' });

    test('Viewer cannot add notes', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        await reportsPage.openNotes(seededReport.report.region);
        await expect(reportsPage.notesPanel()).toBeVisible();   // the panel is open, so a missing input means "not offered"

        await expect(reportsPage.page.getByPlaceholder('Add a note…')).not.toBeVisible();
    });
});

test.describe('Report note drafts', () => {

    test('An unsent note stays with the report it was typed for', async ({ reportsPage, seededReport, adminApi }) => {
        const other = buildReport(seededReport.animalId);
        const otherId = await adminApi.createReport(other);
        const draft = reportsPage.notesPanel().getByPlaceholder('Add a note…');
        try {
            await reportsPage.goTo();
            await reportsPage.openNotes(seededReport.report.region);
            await draft.fill('not sent yet');

            await reportsPage.openNotes(other.region);
            await expect(draft).toHaveValue('');

            await reportsPage.openNotes(seededReport.report.region);
            await expect(draft).toHaveValue('not sent yet');
        } finally {
            await adminApi.deleteReport(otherId).catch(() => {});
        }
    });
});
