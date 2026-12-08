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

test.describe('Map with more reports than one API page', () => {

    test('All pages of reports are shown', async ({ mapPage }) => {
        // a fixed answer: 150 reports, at most 100 per page as in the real API
        await mapPage.page.route(/\/api\/reports(\?|$)/, async route => {
            const page = Number(new URL(route.request().url()).searchParams.get('page') ?? 1);
            const count = Math.max(0, Math.min(100, 150 - (page - 1) * 100));
            const items = Array.from({ length: count }, (_, i) => ({
                id: `report-${page}-${i}`,
                animalId: '00000000-0000-0000-0000-000000000001',
                status: 'Pending',
                reportType: 'Sighting',
                source: 'Manual',
                observedAtUtc: '2026-05-10T10:00:00Z',
                location: { latitude: (i % 100) * 0.5, longitude: page * 10 },
            }));
            await route.fulfill({ json: { items, totalCount: 150 } });
        });

        await mapPage.goTo();

        await expect(mapPage.sightingCount).toHaveText('150 sightings');
    });
});
