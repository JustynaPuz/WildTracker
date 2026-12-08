import { test, expect } from "../../../fixtures/fixtures";
import { buildReport } from "../../../factories/reportFactory";

test.describe('Reports filters', () => {

    test('Filter by species narrows the list', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.speciesFilter.selectOption('Bear');
        await expect(reportsPage.reportsTable).not.toContainText('Wolf');
    });

    test('Filter by status narrows the list', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.statusFilter.selectOption('Pending');
        await expect(reportsPage.reportsTable).not.toContainText('Verified');
    });

    test('Search by animal name narrows the list', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.animalFilterInput.fill('Grizzly');
        await expect(reportsPage.reportsTable).toContainText('Grizzly');
    });

    test('Clear filters resets the filter bar', async ({ reportsPage }) => {
        await reportsPage.goTo();
        await reportsPage.statusFilter.selectOption('Pending');
        await expect(reportsPage.clearFiltersButton).toBeVisible();

        await reportsPage.clearFiltersButton.click();
        await expect(reportsPage.clearFiltersButton).not.toBeVisible();
    });
});

test.describe('Reports pagination', () => {

    test('Next/Prev change the visible page', async ({ reportsPage }) => {
        await reportsPage.goTo();
        const firstRow = reportsPage.page.locator('tbody').getByRole('row').first();
        const firstPageText = await firstRow.textContent();

        await reportsPage.nextButton.click();
        await expect(firstRow).not.toHaveText(firstPageText ?? '');

        await reportsPage.prevButton.click();
        await expect(firstRow).toHaveText(firstPageText ?? '');
    });
});

test.describe('Reports pagination after delete', () => {

    test('Deleting the only report of the last page goes back to the previous page', async ({ reportsPage, seededAnimal, adminApi }) => {
        // 13 reports with 12 per page; the oldest one is alone on page 2
        const reports = Array.from({ length: 13 }, (_, i) => buildReport(seededAnimal.animalId, {
            observedAtUtc: new Date(Date.UTC(2026, 0, 20 - i, 12)).toISOString(),
        }));
        const ids: string[] = [];
        try {
            for (const report of reports) {
                ids.push(await adminApi.createReport(report));
            }
            await reportsPage.goTo();
            await reportsPage.animalFilterInput.fill(seededAnimal.animal.name);
            await expect(reportsPage.page.getByText('1 / 2')).toBeVisible();
            await reportsPage.nextButton.click();

            await reportsPage.deleteReport(reports[12].region);

            await expect(reportsPage.page.locator('tbody').getByRole('row')).toHaveCount(12);
        } finally {
            for (const id of ids) {
                await adminApi.deleteReport(id).catch(() => {});
            }
        }
    });
});
