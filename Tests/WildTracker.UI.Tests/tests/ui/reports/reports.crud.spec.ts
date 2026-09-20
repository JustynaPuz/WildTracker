import { test, expect } from "../../../fixtures/fixtures";
import { generateTestRegion } from "../../../utils/testData";

test.describe('Reports CRUD', () => {

    test('Create report', async ({ reportsPage }) => {
        const region = generateTestRegion();

        await reportsPage.goTo();
        await reportsPage.createReport({
            animalName: 'African Leopard Kruger M1',
            latitude: 1.2345,
            longitude: 6.789,
            region,
        });

        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toContainText(region);

        await reportsPage.deleteReport(region);
    });

    test('Edit report', async ({ reportsPage }) => {
        const region = generateTestRegion();
        const newRegion = generateTestRegion();

        await reportsPage.goTo();
        await reportsPage.createReport({
            animalName: 'African Leopard Kruger M1',
            latitude: 1.2345,
            longitude: 6.789,
            region,
        });

        await reportsPage.editReport(region, { region: newRegion });

        const row = await reportsPage.getReportRowByRegion(newRegion);
        await expect(row).toContainText(newRegion);

        await reportsPage.deleteReport(newRegion);
    });

    test('Delete report', async ({ reportsPage }) => {
        const region = generateTestRegion();

        await reportsPage.goTo();
        await reportsPage.createReport({
            animalName: 'African Leopard Kruger M1',
            latitude: 1.2345,
            longitude: 6.789,
            region,
        });

        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toBeVisible();

        await reportsPage.deleteReport(region);

        const rowAfterDelete = await reportsPage.getReportRowByRegion(region);
        await expect(rowAfterDelete).not.toBeVisible();
    });
});
