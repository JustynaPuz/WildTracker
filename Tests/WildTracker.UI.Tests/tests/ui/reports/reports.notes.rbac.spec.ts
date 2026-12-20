import { test, expect } from "../../../fixtures/fixtures";
import { buildNoteContent } from "../../../factories/noteFactory";

async function openSeededNote({ reportsPage, seededReport, adminApi }: any) {
    const content = buildNoteContent();
    await adminApi.addNote(seededReport.reportId, content);
    await reportsPage.goTo();
    await reportsPage.openNotes(seededReport.report.region);
    await expect(reportsPage.notesPanel()).toContainText(content);
    const card = reportsPage.noteCard(content);
    await expect(card).toBeVisible();
    return card;
}

test.describe('Notes permissions: Viewer', () => {
    test.use({ role: 'Viewer' });

    test('Viewer sees notes but cannot edit or delete them', async ({ reportsPage, seededReport, adminApi }) => {
        const card = await openSeededNote({ reportsPage, seededReport, adminApi });
        await expect(card.getByRole('button', { name: 'Edit' })).not.toBeVisible();
        await expect(card.getByRole('button', { name: 'Delete' })).not.toBeVisible();
    });
});

test.describe('Notes permissions: Ranger', () => {
    test.use({ role: 'Ranger' });

    test('Ranger can edit but not delete notes', async ({ reportsPage, seededReport, adminApi }) => {
        const card = await openSeededNote({ reportsPage, seededReport, adminApi });
        await expect(card.getByRole('button', { name: 'Edit' })).toBeVisible();
        await expect(card.getByRole('button', { name: 'Delete' })).not.toBeVisible();
    });
});

test.describe('Notes permissions: Admin', () => {
    test.use({ role: 'Admin' });

    test('Admin can edit and delete notes', async ({ reportsPage, seededReport, adminApi }) => {
        const card = await openSeededNote({ reportsPage, seededReport, adminApi });
        await expect(card.getByRole('button', { name: 'Edit' })).toBeVisible();
        await expect(card.getByRole('button', { name: 'Delete' })).toBeVisible();
    });
});
