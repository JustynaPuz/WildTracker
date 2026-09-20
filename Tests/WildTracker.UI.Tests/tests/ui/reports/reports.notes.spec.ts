import { test, expect } from "../../../fixtures/fixtures";
import { ReportsPage } from "../../../pages/ReportsPage";
import { generateTestRegion } from "../../../utils/testData";

async function createReportWithNotesOpen(reportsPage: ReportsPage): Promise<string> {
    const region = generateTestRegion();
    await reportsPage.goTo();
    await reportsPage.createReport({
        animalName: 'African Leopard Kruger M1',
        latitude: 1.2345,
        longitude: 6.789,
        region,
    });
    await reportsPage.openNotes(region);
    return region;
}

test.describe('Report notes', () => {

    test('Add a note', async ({ reportsPage }) => {
        const region = await createReportWithNotesOpen(reportsPage);

        await expect(reportsPage.notesPanel()).toContainText('No notes yet.');
        await reportsPage.addNote('first note');

        await expect(reportsPage.notesPanel()).toContainText('first note');
        await expect(reportsPage.notesPanel()).not.toContainText('No notes yet.');

        await reportsPage.deleteReport(region);
    });

    test('Edit a note', async ({ reportsPage }) => {
        const region = await createReportWithNotesOpen(reportsPage);
        await reportsPage.addNote('original note');
        await expect(reportsPage.notesPanel()).toContainText('original note');

        await reportsPage.editNote('original note', 'edited note');

        await expect(reportsPage.notesPanel()).toContainText('edited note');
        await expect(reportsPage.notesPanel()).not.toContainText('original note');

        await reportsPage.deleteReport(region);
    });

    test('Delete a note', async ({ reportsPage }) => {
        const region = await createReportWithNotesOpen(reportsPage);
        await reportsPage.addNote('note to delete');
        await expect(reportsPage.notesPanel()).toContainText('note to delete');

        await reportsPage.deleteNote('note to delete');

        await expect(reportsPage.notesPanel()).toContainText('No notes yet.');

        await reportsPage.deleteReport(region);
    });
});

test.describe('Report notes as Viewer', () => {
    test.use({ role: 'Viewer' });

    test('Viewer cannot add notes', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.firstDataRow().getByRole('button', { name: 'Notes', exact: true }).click();

        await expect(reportsPage.page.getByPlaceholder('Add a note…')).not.toBeVisible();
    });
});
