import { test, expect } from "../../../fixtures/fixtures";
import { buildAnimal } from "../../../factories/animalFactory";

test.describe('Animals form validation', () => {

    test('Identifier is required', async ({ animalPage }) => {
        await animalPage.goTo();
        await animalPage.addAnimalButton.click();
        await animalPage.addName.fill('no identifier');
        await animalPage.saveAnimalButton.click();

        await expect(animalPage.addIdentifier).toBeVisible();
        await expect.poll(() => animalPage.addIdentifier.evaluate((el: HTMLInputElement) => el.validity.valueMissing)).toBe(true);
    });

    test('Name is required', async ({ animalPage }) => {
        await animalPage.goTo();
        await animalPage.addAnimalButton.click();
        await animalPage.addIdentifier.fill(buildAnimal().identifier);
        await animalPage.saveAnimalButton.click();

        await expect(animalPage.addName).toBeVisible();
        await expect.poll(() => animalPage.addName.evaluate((el: HTMLInputElement) => el.validity.valueMissing)).toBe(true);
    });

    test('Cancel closes the add form', async ({ animalPage }) => {
        await animalPage.goTo();
        await animalPage.addAnimalButton.click();
        await expect(animalPage.addIdentifier).toBeVisible();

        await animalPage.cancelAnimalButton.click();
        await expect(animalPage.addIdentifier).not.toBeVisible();
    });

    test('Duplicate identifier is rejected', async ({ animalPage, seededAnimal }) => {
        await animalPage.goTo();
        await animalPage.addAnimal(seededAnimal.animal.identifier, 'duplicate', 'Wolf', 'Healthy', 'desc');

        await expect(animalPage.page.getByText('Failed to create animal.')).toBeVisible();
    });
});
