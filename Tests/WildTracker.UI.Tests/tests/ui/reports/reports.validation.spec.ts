import { test, expect } from "../../../fixtures/fixtures";

test.describe('Reports form', () => {

    test('Animal is required when creating a report', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.newReportButton.click();
        await reportsPage.saveReportButton.click();

        await expect(reportsPage.createAnimalSelect).toBeVisible();
        await expect.poll(() => reportsPage.createAnimalSelect.evaluate((el: HTMLSelectElement) => el.validity.valueMissing)).toBe(true);
    });

    test('Out-of-range latitude is rejected by the API', async ({ reportsPage, seededAnimal }) => {
        await reportsPage.goTo();
        await reportsPage.createReport({
            animalName: seededAnimal.animal.name,
            latitude: 999,
            longitude: 6.789,
            region: 'e2e-invalid-latitude',
        });

        await expect(reportsPage.page.getByText('Failed to create report.')).toBeVisible();
    });

    test('Cancel closes the new report form', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.newReportButton.click();
        await expect(reportsPage.createAnimalSelect).toBeVisible();

        await reportsPage.cancelReportButton.click();
        await expect(reportsPage.createAnimalSelect).not.toBeVisible();
    });
});

test.describe('Reports date filters', () => {

    test('From date in the far future shows no reports', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.fromFilter.fill('2099-01-01');
        await expect(reportsPage.page.getByText('No reports found.')).toBeVisible();
    });

    test('To date in the far past shows no reports', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.toFilter.fill('1990-01-01');
        await expect(reportsPage.page.getByText('No reports found.')).toBeVisible();
    });

    test('Date range containing today shows a just-created report', async ({ reportsPage, seededReport }) => {
        const today = new Date().toISOString().slice(0, 10);

        await reportsPage.goTo();
        await reportsPage.fromFilter.fill(today);
        await reportsPage.toFilter.fill(today);

        await expect(await reportsPage.getReportRowByRegion(seededReport.report.region)).toBeVisible();
    });
});
