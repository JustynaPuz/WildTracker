import { test, expect } from "../../../fixtures/fixtures";
import { ReportsPage } from "../../../pages/ReportsPage";
import { generateTestRegion } from "../../../utils/testData";

async function createPendingReport(reportsPage: ReportsPage): Promise<string> {
    const region = generateTestRegion();
    await reportsPage.goTo();
    await reportsPage.createReport({
        animalName: 'African Leopard Kruger M1',
        latitude: 1.2345,
        longitude: 6.789,
        region,
    });
    await expect(await reportsPage.getReportRowByRegion(region)).toContainText('Pending');
    return region;
}

test.describe('Reports workflow', () => {

    test('Approve moves a pending report to Verified', async ({ reportsPage }) => {
        const region = await createPendingReport(reportsPage);

        await reportsPage.approveReport(region);

        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toContainText('Verified');

        await reportsPage.deleteReport(region);
    });

    test('Reject moves a pending report to Rejected', async ({ reportsPage }) => {
        const region = await createPendingReport(reportsPage);

        await reportsPage.rejectReport(region);

        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toContainText('Rejected');

        await reportsPage.deleteReport(region);
    });

    test('Resolve moves a verified report to Resolved', async ({ reportsPage }) => {
        const region = await createPendingReport(reportsPage);

        await reportsPage.approveReport(region);
        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toContainText('Verified');

        await reportsPage.resolveReport(region);
        await expect(row).toContainText('Resolved');

        await reportsPage.deleteReport(region);
    });
});
