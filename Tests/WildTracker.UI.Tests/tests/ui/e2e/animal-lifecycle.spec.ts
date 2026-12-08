import { test, expect } from "../../../fixtures/fixtures";
import { AnimalPage } from "../../../pages/AnimalPage";
import { ReportsPage } from "../../../pages/ReportsPage";
import { MapPage } from "../../../pages/MapPage";
import { buildAnimal } from "../../../factories/animalFactory";
import { randomBetween } from "../../../factories/random";
import { generateTestRegion } from "../../../utils/testData";

test.describe('E2E: animal lifecycle', () => {

    test('Admin registers an animal and updates its health, a Ranger reports two sightings, the map reflects them, Admin retires the animal', async ({ pageAs }) => {
        const animal = buildAnimal({ healthStatus: 'Healthy' });
        const { identifier: id, name: animalName } = animal;
        const firstRegion = generateTestRegion();
        const secondRegion = generateTestRegion();

        // Admin registers the animal and later marks it as injured
        const adminAnimals = new AnimalPage(await pageAs('Admin'));
        await adminAnimals.goTo();
        await adminAnimals.addAnimal(id, animalName, animal.species, animal.healthStatus, animal.description);
        const animalRow = await adminAnimals.getAnimalRow(id);
        await expect(animalRow).toContainText(animalName);
        await adminAnimals.editAnimal(id, { health: 'Injured' });
        await expect(animalRow).toContainText('Injured');

        // Ranger reports two sightings of the new animal
        const rangerPage = await pageAs('Ranger');
        const rangerReports = new ReportsPage(rangerPage);
        await rangerReports.goTo();
        for (const region of [firstRegion, secondRegion]) {
            await rangerReports.createReport({
                animalName,
                latitude: randomBetween(-80, 80),
                longitude: randomBetween(-170, 170),
                region,
            });
            await expect(await rangerReports.getReportRowByRegion(region)).toContainText('Pending');
        }

        // Admin verifies only the first sighting
        const adminReports = new ReportsPage(adminAnimals.page);
        await adminReports.nav.reports.click();
        await adminReports.approveReport(firstRegion);
        await expect(await adminReports.getReportRowByRegion(firstRegion)).toContainText('Verified');

        // the map shows both sightings of the animal, and one of them once filtered to Verified
        const rangerMap = new MapPage(rangerPage);
        await rangerMap.nav.map.click();
        await expect(rangerMap.heading).toBeVisible();
        await rangerMap.animalFilter.selectOption({ label: animalName });
        await expect(rangerMap.sightingCount).toHaveText('2 sightings');
        await rangerMap.statusFilter.selectOption('Verified');
        await expect(rangerMap.sightingCount).toHaveText('1 sighting');

        // Admin removes the sightings first, then the animal itself
        for (const region of [firstRegion, secondRegion]) {
            await adminReports.deleteReport(region);
            await expect(await adminReports.getReportRowByRegion(region)).not.toBeVisible();
        }
        await adminAnimals.nav.animals.click();
        await adminAnimals.deleteAnimal(id);
        await expect(await adminAnimals.getAnimalRow(id)).not.toBeVisible();
    });
});
