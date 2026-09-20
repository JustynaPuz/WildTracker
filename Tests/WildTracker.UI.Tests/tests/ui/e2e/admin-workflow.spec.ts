import { test, expect } from "../../../fixtures/fixtures";
import { buildAnimal } from "../../../factories/animalFactory";
import { randomBetween } from "../../../factories/random";
import { generateTestRegion } from "../../../utils/testData";
import { buildNoteContent } from "../../../factories/noteFactory";

test.describe('E2E: admin workflow', () => {

    test('Admin creates an animal, reports a sighting of it, annotates and approves it, then cleans up', async ({ animalPage, reportsPage }) => {
        const animal = buildAnimal();
        const { identifier: id, name: animalName } = animal;
        const region = generateTestRegion();
        const latitude = randomBetween(-80, 80);
        const longitude = randomBetween(-170, 170);
        const noteContent = buildNoteContent();

        await animalPage.goTo();
        await animalPage.addAnimal(id, animalName, animal.species, animal.healthStatus, animal.description);
        await animalPage.searchInput.fill(id);
        await expect(animalPage.animalTable).toContainText(id);

        await reportsPage.nav.reports.click();
        await reportsPage.createReport({ animalName, latitude, longitude, region });
        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toContainText(animalName);
        await expect(row).toContainText('Pending');

        await reportsPage.openNotes(region);
        await reportsPage.addNote(noteContent);
        await expect(reportsPage.notesPanel()).toContainText(noteContent);

        await reportsPage.approveReport(region);
        await expect(row).toContainText('Verified');

        await reportsPage.nav.statistics.click();
        await expect(reportsPage.page).toHaveURL('/stats');
        await reportsPage.nav.reports.click();

        await reportsPage.deleteReport(region);
        await expect(await reportsPage.getReportRowByRegion(region)).not.toBeVisible();

        await animalPage.nav.animals.click();
        await animalPage.deleteAnimal(id);
    });
});
