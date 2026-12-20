import { test, expect } from '../../../fixtures/fixtures';

test.describe('Viewer', () => {
    test.use({ role: 'Viewer' });

    test('Viewer cannot see New Report button', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await expect(reportsPage.reportsTable).toBeVisible();    // the page has rendered
        await expect(reportsPage.newReportButton).not.toBeVisible();
    });

    test('Viewer cannot edit reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Edit' })).not.toBeVisible();
    });

    test('Viewer cannot delete reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Delete' })).not.toBeVisible();
    });

    test('Viewer cannot approve or reject pending reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Approve' })).not.toBeVisible();
        await expect(row.getByRole('button', { name: 'Reject' })).not.toBeVisible();
    });
});

test.describe('Ranger', () => {
    test.use({ role: 'Ranger' });

    test('Ranger can see New Report button', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await expect(reportsPage.newReportButton).toBeVisible();
    });

    test('Ranger can edit reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Edit' })).toBeVisible();
    });

    test('Ranger cannot delete reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Delete' })).not.toBeVisible();
    });

    test('Ranger can approve and reject pending reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Approve' })).toBeVisible();
        await expect(row.getByRole('button', { name: 'Reject' })).toBeVisible();
    });
});

test.describe('Admin', () => {
    test.use({ role: 'Admin' });

    test('Admin can see New Report button', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await expect(reportsPage.newReportButton).toBeVisible();
    });

    test('Admin can edit reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Edit' })).toBeVisible();
    });

    test('Admin can delete reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Delete' })).toBeVisible();
    });

    test('Admin can approve and reject pending reports', async ({ reportsPage, seededReport }) => {
        await reportsPage.goTo();
        const row = await reportsPage.visibleReportRow(seededReport.report.region);
        await expect(row.getByRole('button', { name: 'Approve' })).toBeVisible();
        await expect(row.getByRole('button', { name: 'Reject' })).toBeVisible();
    });
});
