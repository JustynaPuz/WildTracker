import { test, expect } from "../../../fixtures/fixtures";

test.describe('Map', () => {

    test('Filtering by status changes the sighting count', async ({ mapPage }) => {
        await mapPage.goTo();
        const before = await mapPage.sightingCount.textContent();

        await mapPage.statusFilter.selectOption('Pending');

        await expect(mapPage.sightingCount).not.toHaveText(before ?? '');
    });

    test('Legend shows all four statuses', async ({ mapPage }) => {
        await mapPage.goTo();
        await expect(mapPage.legendItem('Pending')).toBeVisible();
        await expect(mapPage.legendItem('Verified')).toBeVisible();
        await expect(mapPage.legendItem('Rejected')).toBeVisible();
        await expect(mapPage.legendItem('Resolved')).toBeVisible();
    });
});
