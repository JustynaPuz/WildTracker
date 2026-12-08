import { test, expect } from "../../../fixtures/fixtures";
import { buildReport } from "../../../factories/reportFactory";

test.describe('Reports workflow', () => {

    test('Approve moves a pending report to Verified', async ({ reportsPage, seededReport }) => {
        const { region } = seededReport.report;

        await reportsPage.goTo();
        await expect(await reportsPage.getReportRowByRegion(region)).toContainText('Pending');

        await reportsPage.approveReport(region);
        await expect(await reportsPage.getReportRowByRegion(region)).toContainText('Verified');
    });

    test('Reject moves a pending report to Rejected', async ({ reportsPage, seededReport }) => {
        const { region } = seededReport.report;

        await reportsPage.goTo();
        await reportsPage.rejectReport(region);
        await expect(await reportsPage.getReportRowByRegion(region)).toContainText('Rejected');
    });

    test('Resolve moves a verified report that requires action to Resolved', async ({ reportsPage, seededAnimal, adminApi }) => {
        // only Injury, Death and DangerousBehavior reports can be resolved
        const report = buildReport(seededAnimal.animalId, { reportType: 'Injury' });
        const reportId = await adminApi.createReport(report);
        try {
            await adminApi.approveReport(reportId);

            await reportsPage.goTo();
            await expect(await reportsPage.getReportRowByRegion(report.region)).toContainText('Verified');

            await reportsPage.resolveReport(report.region);
            await expect(await reportsPage.getReportRowByRegion(report.region)).toContainText('Resolved');
        } finally {
            await adminApi.deleteReport(reportId).catch(() => {});
        }
    });

    test('Resolve is not offered for a verified sighting', async ({ reportsPage, seededReport, adminApi }) => {
        // the seeded report is a plain Sighting: verification is its final step
        const { region } = seededReport.report;
        await adminApi.approveReport(seededReport.reportId);

        await reportsPage.goTo();
        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toContainText('Verified');
        await expect(row.getByRole('button', { name: 'Resolve' })).not.toBeVisible();
    });

    test('Edit is not offered for a verified report', async ({ reportsPage, seededReport, adminApi }) => {
        const { region } = seededReport.report;
        await adminApi.approveReport(seededReport.reportId);

        await reportsPage.goTo();
        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toContainText('Verified');
        await expect(row.getByRole('button', { name: 'Edit' })).not.toBeVisible();
    });
});
