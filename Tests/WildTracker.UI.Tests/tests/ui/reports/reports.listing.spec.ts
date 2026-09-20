import { test, expect } from "../../../fixtures/fixtures";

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
