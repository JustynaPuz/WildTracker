import { test, expect } from "../../../fixtures/fixtures";
import { buildAnimal } from "../../../factories/animalFactory";

test.describe('Animals CRUD', () => {

    test('Add animal', async ({ animalPage, adminApi }) => {
        const animal = buildAnimal();

        await animalPage.goTo();
        await animalPage.addAnimal(animal.identifier, animal.name, animal.species, animal.healthStatus, animal.description);
        await animalPage.searchInput.fill(animal.identifier);
        await expect(animalPage.animalTable).toContainText(animal.identifier);

        await adminApi.deleteAnimal(await adminApi.findAnimalIdByName(animal.name));
    });

    test('Edit animal', async ({ animalPage, seededAnimal }) => {
        const { identifier } = seededAnimal.animal;
        const newSpecies = seededAnimal.animal.species === 'Bear' ? 'Wolf' : 'Bear';

        await animalPage.goTo();
        await animalPage.editAnimal(identifier, { species: newSpecies });
        await animalPage.searchInput.fill(identifier);

        const row = await animalPage.getAnimalRow(identifier);
        await expect(row.getByRole('cell', { name: newSpecies, exact: true })).toBeVisible();
    });

    test('Delete animal', async ({ animalPage, seededAnimal }) => {
        const { identifier } = seededAnimal.animal;

        await animalPage.goTo();
        await animalPage.searchInput.fill(identifier);
        await expect(animalPage.animalTable).toContainText(identifier);

        await animalPage.deleteAnimal(identifier);
        await expect(animalPage.animalTable).not.toContainText(identifier);
    });
});
