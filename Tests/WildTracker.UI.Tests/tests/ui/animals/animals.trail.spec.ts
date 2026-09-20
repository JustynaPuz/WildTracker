import { test, expect } from "../../../fixtures/fixtures";

test.describe('Animal movement trail', () => {

    test('Trail shows a sighting recorded for the animal', async ({ animalPage, seededReport }) => {
        const { identifier } = seededReport.animal;

        await animalPage.goTo();
        const row = await animalPage.getAnimalRow(identifier);
        await row.getByRole('button', { name: 'Trail', exact: true }).click();

        await expect(animalPage.page.getByText('Movement trail')).toContainText(identifier);
        await expect(animalPage.page.getByText('1 sighting', { exact: true })).toBeVisible();
        await expect(animalPage.page.getByText(seededReport.report.region)).toBeVisible();
    });

    test('Trail of an animal without reports says so, and can be hidden', async ({ animalPage, seededAnimal }) => {
        const { identifier } = seededAnimal.animal;

        await animalPage.goTo();
        const row = await animalPage.getAnimalRow(identifier);
        await row.getByRole('button', { name: 'Trail', exact: true }).click();
        await expect(animalPage.page.getByText('No sightings recorded yet.')).toBeVisible();

        await row.getByRole('button', { name: 'Hide Trail' }).click();
        await expect(animalPage.page.getByText('No sightings recorded yet.')).not.toBeVisible();
    });
});
