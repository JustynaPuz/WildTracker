import { test, expect } from "../../../fixtures/fixtures";
import { ReportsPage } from "../../../pages/ReportsPage";
import { generateTestRegion } from "../../../utils/testData";

test.describe('E2E: report lifecycle across roles', () => {

    test('Ranger reports an injured animal, Admin verifies and resolves it, Viewer sees the outcome', async ({ pageAs }) => {
        const region = generateTestRegion();

        const rangerPage = await pageAs('Ranger');
        const rangerReports = new ReportsPage(rangerPage);
        await rangerReports.goTo();
        await rangerReports.createReport({
            animalName: 'African Leopard Kruger M1',
            latitude: 1.2345,
            longitude: 6.789,
            region,
            reportType: 'Injury',   // an injury needs action, so after verification it can be resolved
        });
        await expect(await rangerReports.getReportRowByRegion(region)).toContainText('Pending');

        const adminPage = await pageAs('Admin');
        const adminReports = new ReportsPage(adminPage);
        await adminReports.goTo();
        await adminReports.approveReport(region);
        await expect(await adminReports.getReportRowByRegion(region)).toContainText('Verified');

        const viewerPage = await pageAs('Viewer');
        const viewerReports = new ReportsPage(viewerPage);
        await viewerReports.goTo();
        const viewerRow = await viewerReports.getReportRowByRegion(region);
        await expect(viewerRow).toContainText('Verified');
        await expect(viewerRow.getByRole('button', { name: 'Resolve' })).not.toBeVisible();

        await adminReports.resolveReport(region);
        await expect(await adminReports.getReportRowByRegion(region)).toContainText('Resolved');

        await adminReports.deleteReport(region);
        await expect(await adminReports.getReportRowByRegion(region)).not.toBeVisible();
    });
});
