import { test, expect } from "../../../fixtures/fixtures";
import { generateAnimalIdentifier, generateTestRegion } from "../../../utils/testData";

test.describe('E2E: admin workflow', () => {

    test('Admin creates an animal, reports a sighting of it, annotates and approves it, then cleans up', async ({ animalPage, reportsPage }) => {
        const id = generateAnimalIdentifier();
        const animalName = `E2E ${id}`;
        const region = generateTestRegion();

        await animalPage.goTo();
        await animalPage.addAnimal(id, animalName, 'Wolf', 'Healthy', 'created by e2e journey');
        await animalPage.searchInput.fill(id);
        await expect(animalPage.animalTable).toContainText(id);

        await reportsPage.nav.reports.click();
        await reportsPage.createReport({ animalName, latitude: 52.1, longitude: 21.0, region });
        const row = await reportsPage.getReportRowByRegion(region);
        await expect(row).toContainText(animalName);
        await expect(row).toContainText('Pending');

        await reportsPage.openNotes(region);
        await reportsPage.addNote('sighting confirmed on site');
        await expect(reportsPage.notesPanel()).toContainText('sighting confirmed on site');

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
