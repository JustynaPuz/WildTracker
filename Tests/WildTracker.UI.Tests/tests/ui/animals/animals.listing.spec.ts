import { test, expect } from "../../../fixtures/fixtures";

test.describe('Animals filters', () => {

    test('Filter by species narrows the list', async ({ animalPage }) => {
        await animalPage.goTo();
        await animalPage.selectSpecies.selectOption('Lynx');
        await expect(animalPage.animalTable).toContainText('Lynx');
        await expect(animalPage.animalTable).not.toContainText('Wolf');
    });

    test('Filter by health status narrows the list', async ({ animalPage }) => {
        await animalPage.goTo();
        await animalPage.selectHealthStatus.selectOption('Injured');
        await expect(animalPage.animalTable).not.toContainText('Healthy');
    });

    test('Search narrows the list', async ({ animalPage }) => {
        await animalPage.goTo();
        await animalPage.searchInput.fill('Grizzly');
        await expect(animalPage.animalTable).toContainText('Grizzly');
        await expect(animalPage.animalTable).not.toContainText('Wolf');
    });
});

test.describe('Animals pagination', () => {

    test('Next/Prev change the visible page', async ({ animalPage }) => {
        await animalPage.goTo();
        const firstRow = animalPage.page.locator('tbody').getByRole('row').first();
        const firstPageText = await firstRow.textContent();

        await animalPage.nextButton.click();
        await expect(firstRow).not.toHaveText(firstPageText ?? '');

        await animalPage.prevButton.click();
        await expect(firstRow).toHaveText(firstPageText ?? '');
    });
});
