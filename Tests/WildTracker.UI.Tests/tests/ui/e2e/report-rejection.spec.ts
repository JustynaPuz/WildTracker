import { test, expect } from "../../../fixtures/fixtures";
import { ReportsPage } from "../../../pages/ReportsPage";
import { buildNoteContent } from "../../../factories/noteFactory";
import { generateTestRegion } from "../../../utils/testData";

// seeded animal, as in report-lifecycle.spec.ts
const ANIMAL_NAME = 'African Leopard Kruger M1';

test.describe('E2E: rejected report', () => {

    test('Ranger reports a doubtful sighting, Admin explains in a note and rejects it, Ranger and Viewer see the decision', async ({ pageAs }) => {
        const region = generateTestRegion();
        const explanation = buildNoteContent();

        const rangerReports = new ReportsPage(await pageAs('Ranger'));
        await rangerReports.goTo();
        await rangerReports.createReport({
            animalName: ANIMAL_NAME,
            latitude: 1.2345,
            longitude: 6.789,
            region,
            description: 'Tracks only, animal not seen',
        });
        await expect(await rangerReports.getReportRowByRegion(region)).toContainText('Pending');

        // Admin leaves an explanation and rejects the report
        const adminReports = new ReportsPage(await pageAs('Admin'));
        await adminReports.goTo();
        await adminReports.openNotes(region);
        await adminReports.addNote(explanation);
        await expect(adminReports.notesPanel()).toContainText(explanation);
        await adminReports.rejectReport(region);
        const adminRow = await adminReports.getReportRowByRegion(region);
        await expect(adminRow).toContainText('Rejected');
        // a rejected report is final: no further transitions are offered
        await expect(adminRow.getByRole('button', { name: 'Approve' })).not.toBeVisible();
        await expect(adminRow.getByRole('button', { name: 'Resolve' })).not.toBeVisible();

        // Ranger sees the outcome and the reason
        await rangerReports.page.reload();
        const rangerRow = await rangerReports.getReportRowByRegion(region);
        await expect(rangerRow).toContainText('Rejected');
        await rangerReports.openNotes(region);
        await expect(rangerReports.notesPanel()).toContainText(explanation);

        // Viewer sees the same, read-only
        const viewerReports = new ReportsPage(await pageAs('Viewer'));
        await viewerReports.goTo();
        const viewerRow = await viewerReports.getReportRowByRegion(region);
        await expect(viewerRow).toContainText('Rejected');
        await viewerReports.openNotes(region);
        await expect(viewerReports.notesPanel()).toContainText(explanation);
        await expect(viewerReports.notesPanel().getByPlaceholder('Add a note…')).not.toBeVisible();

        await adminReports.deleteReport(region);
        await expect(await adminReports.getReportRowByRegion(region)).not.toBeVisible();
    });
});
