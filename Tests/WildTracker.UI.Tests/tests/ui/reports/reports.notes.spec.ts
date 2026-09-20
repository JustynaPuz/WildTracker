import { test, expect } from "../../../fixtures/fixtures";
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

        await expect(reportsPage.page.getByPlaceholder('Add a note…')).not.toBeVisible();
    });
});
