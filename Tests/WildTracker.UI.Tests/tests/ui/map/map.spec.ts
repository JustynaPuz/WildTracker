import { test, expect } from "../../../fixtures/fixtures";

test.describe('Map', () => {

    test('Filtering by status changes the sighting count', async ({ mapPage }) => {
        await mapPage.goTo();
        const before = await mapPage.sightingCount.textContent();

        await mapPage.statusFilter.selectOption('Pending');

        await expect(mapPage.sightingCount).not.toHaveText(before ?? '');
    });

    test('Status filter shows exactly the sightings of that status', async ({ mapPage }) => {
        // fixed data, so the expected counts do not depend on what the database or other tests hold
        const reports = [['Pending', 1], ['Pending', 2], ['Verified', 3], ['Rejected', 4]].map(([status, n]) => ({
            id: `report-${n}`,
            animalId: '00000000-0000-0000-0000-000000000001',
            status,
            reportType: 'Sighting',
            source: 'Manual',
            observedAtUtc: '2026-05-10T10:00:00Z',
            location: { latitude: Number(n) * 0.5, longitude: 20 },
        }));
        // the filter is applied by the API, so the stub has to apply it too
        await mapPage.page.route(/\/api\/reports(\?|$)/, route => {
            const status = new URL(route.request().url()).searchParams.get('status');
            const items = status ? reports.filter(r => r.status === status) : reports;
            return route.fulfill({ json: { items, totalCount: items.length } });
        });

        await mapPage.goTo();
        await expect(mapPage.sightingCount).toHaveText('4 sightings');

        await mapPage.statusFilter.selectOption('Pending');
        await expect(mapPage.sightingCount).toHaveText('2 sightings');

        await mapPage.statusFilter.selectOption('Verified');
        await expect(mapPage.sightingCount).toHaveText('1 sighting');

        await mapPage.statusFilter.selectOption('Resolved');
        await expect(mapPage.sightingCount).toHaveText('0 sightings');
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
