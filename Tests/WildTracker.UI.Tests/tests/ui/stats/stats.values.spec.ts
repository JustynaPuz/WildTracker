import { test, expect } from "../../../fixtures/fixtures";

/**
 * The cards of the numeric-format checks in stats.spec.ts would accept any number. These tests pin the values:
 * the API answers are stubbed, so the page must show exactly what it is given (field mapping, labels, ordering),
 * independent of what other tests write to the database at the same time.
 */
const SUMMARY = {
    totalAnimals: 11, totalReports: 20, pendingReports: 5, verifiedReports: 9,
    rejectedReports: 3, resolvedReports: 3, totalNotes: 7, totalUsers: 4, links: [],
};

test.describe('Statistics shows what the API reports', () => {

    test('Every summary card shows its own value', async ({ statsPage }) => {
        await statsPage.page.route('**/api/stats/summary', route => route.fulfill({ json: SUMMARY }));
        await statsPage.goTo();

        await expect(statsPage.cardValue('Animals')).toHaveText('11');
        await expect(statsPage.cardValue('Total Reports')).toHaveText('20');
        await expect(statsPage.cardValue('Pending')).toHaveText('5');
        await expect(statsPage.cardValue('Verified')).toHaveText('9');
        await expect(statsPage.cardValue('Rejected')).toHaveText('3');
        await expect(statsPage.cardValue('Resolved')).toHaveText('3');
        await expect(statsPage.cardValue('Notes')).toHaveText('7');
        await expect(statsPage.cardValue('Users')).toHaveText('4');
    });

    test('Species and month rows show label and count', async ({ statsPage }) => {
        await statsPage.page.route('**/api/stats/by-species', route => route.fulfill({
            json: { items: [{ species: 'Wolf', count: 8 }, { species: 'Lynx', count: 2 }] },
        }));
        await statsPage.page.route('**/api/stats/by-month**', route => route.fulfill({
            json: { items: [{ year: 2026, month: 10, count: 6, label: '2026-10' }, { year: 2026, month: 11, count: 1, label: '2026-11' }] },
        }));
        await statsPage.goTo();

        const species = statsPage.bySpeciesHeading.locator('xpath=..');
        await expect(species).toContainText('Wolf');
        await expect(species.getByText('8', { exact: true })).toBeVisible();
        await expect(species).toContainText('Lynx');
        const months = statsPage.byMonthHeading.locator('xpath=..');
        await expect(months).toContainText('2026-10');
        await expect(months.getByText('6', { exact: true })).toBeVisible();
        await expect(months).toContainText('2026-11');
    });

    test('Empty breakdowns say there is no data', async ({ statsPage }) => {
        await statsPage.page.route('**/api/stats/by-species', route => route.fulfill({ json: { items: [] } }));
        await statsPage.page.route('**/api/stats/by-month**', route => route.fulfill({ json: { items: [] } }));
        await statsPage.goTo();

        await expect(statsPage.page.getByText('No data yet.')).toHaveCount(2);
    });

    test('A failing statistics request shows an error instead of zeros', async ({ statsPage }) => {
        await statsPage.page.route('**/api/stats/summary', route => route.fulfill({ status: 500 }));
        await statsPage.goTo();

        await expect(statsPage.page.getByText('Failed to load statistics.')).toBeVisible();
        await expect(statsPage.heading).not.toBeVisible();
    });

    test('Against the real API the status cards add up to the total', async ({ statsPage, seededReport }) => {
        // one response renders all cards, so this holds even while other tests change the data
        await statsPage.goTo();
        await expect(statsPage.cardValue('Total Reports')).toHaveText(/^\d+$/);

        const read = async (label: string) => Number(await statsPage.cardValue(label).innerText());
        const parts = [await read('Pending'), await read('Verified'), await read('Rejected'), await read('Resolved')];

        expect(parts.reduce((a, b) => a + b, 0)).toBe(await read('Total Reports'));
        expect(await read('Pending')).toBeGreaterThanOrEqual(1);   // the seeded report is pending
    });
});

test.describe('Dashboard shows what the API reports', () => {

    test('Every metric card shows its own value', async ({ dashboardPage }) => {
        await dashboardPage.page.route('**/api/stats/summary', route => route.fulfill({ json: SUMMARY }));
        await dashboardPage.goTo();

        await expect(dashboardPage.metricValue('Tracked Animals')).toHaveText('11');
        await expect(dashboardPage.metricValue('Pending Reports')).toHaveText('5');
        await expect(dashboardPage.metricValue('Verified Reports')).toHaveText('9');
        await expect(dashboardPage.metricValue('Resolved Reports')).toHaveText('3');
        await expect(dashboardPage.metricValue('Total Reports')).toHaveText('20');
        await expect(dashboardPage.metricValue('Observation Notes')).toHaveText('7');
        await expect(dashboardPage.metricValue('Rejected Reports')).toHaveText('3');
    });
});
