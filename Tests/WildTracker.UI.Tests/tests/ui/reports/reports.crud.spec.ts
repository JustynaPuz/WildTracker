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

test.describe('Reports edit in a time zone ahead of UTC', () => {
    // CI runs in UTC, where a mistake in converting between UTC and local time cannot show
    test.use({ timezoneId: 'Europe/Warsaw' });

    test('Saving an edit without changes keeps the observation time', async ({ reportsPage, seededAnimal, adminApi }) => {
        const observedAtUtc = '2026-05-10T10:30:00Z';
        const report = buildReport(seededAnimal.animalId, { observedAtUtc });
        const reportId = await adminApi.createReport(report);
        try {
            await reportsPage.goTo();
            // the fixed date is far down the list, so narrow it to this animal
            await reportsPage.animalFilterInput.fill(seededAnimal.animal.name);
            await reportsPage.editReport(report.region, {});
            await expect(reportsPage.saveEditButton).toBeHidden();

            const saved = await adminApi.getReport(reportId);
            expect(Date.parse(saved.observedAtUtc)).toBe(Date.parse(observedAtUtc));
        } finally {
            await adminApi.deleteReport(reportId).catch(() => {});
        }
    });
});

test.describe('Reports double submit', () => {

    test('Clicking Save twice creates one report', async ({ reportsPage, seededAnimal, adminApi }) => {
        const report = buildReport(seededAnimal.animalId);
        // keeps the first request pending long enough for the second click
        await reportsPage.page.route(/\/api\/reports$/, async route => {
            if (route.request().method() === 'POST') {
                await new Promise(resolve => setTimeout(resolve, 1000));
            }
            await route.continue();
        });

        try {
            await reportsPage.goTo();
            await reportsPage.createReport({
                animalName: seededAnimal.animal.name,
                latitude: report.latitude,
                longitude: report.longitude,
                region: report.region,
            });
            await reportsPage.saveReportButton.click();

            await expect(await reportsPage.getReportRowByRegion(report.region)).toHaveCount(1);
            expect(await adminApi.findReportIds(seededAnimal.animalId)).toHaveLength(1);
        } finally {
            for (const id of await adminApi.findReportIds(seededAnimal.animalId)) {
                await adminApi.deleteReport(id).catch(() => {});
            }
        }
    });
});
