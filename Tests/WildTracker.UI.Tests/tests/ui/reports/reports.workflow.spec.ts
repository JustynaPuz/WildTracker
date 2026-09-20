import { test, expect } from "../../../fixtures/fixtures";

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

    test('Resolve moves a verified report to Resolved', async ({ reportsPage, seededReport, adminApi }) => {
        const { region } = seededReport.report;
        await adminApi.approveReport(seededReport.reportId);

        await reportsPage.goTo();
        await expect(await reportsPage.getReportRowByRegion(region)).toContainText('Verified');

        await reportsPage.resolveReport(region);
        await expect(await reportsPage.getReportRowByRegion(region)).toContainText('Resolved');
    });
});
