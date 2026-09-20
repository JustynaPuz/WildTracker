import { test, expect } from "../../../fixtures/fixtures";

test.describe('Statistics', () => {

    test('Summary cards show numeric values', async ({ statsPage }) => {
        await statsPage.goTo();

        await expect(statsPage.cardValue('Total Reports')).toHaveText(/^\d+$/);
        await expect(statsPage.cardValue('Pending')).toHaveText(/^\d+$/);
        await expect(statsPage.cardValue('Notes')).toHaveText(/^\d+$/);
    });

    test('Species and month breakdown charts are visible', async ({ statsPage }) => {
        await statsPage.goTo();

        await expect(statsPage.bySpeciesHeading).toBeVisible();
        await expect(statsPage.byMonthHeading).toBeVisible();
    });
});
