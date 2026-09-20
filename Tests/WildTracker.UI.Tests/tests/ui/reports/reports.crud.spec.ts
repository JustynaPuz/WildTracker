import { test, expect } from "../../../fixtures/fixtures";
import { buildReport } from "../../../factories/reportFactory";
import { generateTestRegion } from "../../../utils/testData";

test.describe('Reports CRUD', () => {

    test('Create report', async ({ reportsPage, seededAnimal }) => {
        const report = buildReport(seededAnimal.animalId);

        await reportsPage.goTo();
        await reportsPage.createReport({
            animalName: seededAnimal.animal.name,
            latitude: report.latitude,
            longitude: report.longitude,
            region: report.region,
        });

        const row = await reportsPage.getReportRowByRegion(report.region);
        await expect(row).toContainText(report.region);
        await expect(row).toContainText(seededAnimal.animal.name);

        await reportsPage.deleteReport(report.region);
    });

    test('Edit report', async ({ reportsPage, seededReport }) => {
        const newRegion = generateTestRegion();

        await reportsPage.goTo();
        await reportsPage.editReport(seededReport.report.region, { region: newRegion });

        const row = await reportsPage.getReportRowByRegion(newRegion);
        await expect(row).toContainText(newRegion);
    });

    test('Delete report', async ({ reportsPage, seededReport }) => {
        const { region } = seededReport.report;

        await reportsPage.goTo();
        await expect(await reportsPage.getReportRowByRegion(region)).toBeVisible();

        await reportsPage.deleteReport(region);
        await expect(await reportsPage.getReportRowByRegion(region)).not.toBeVisible();
    });
});
