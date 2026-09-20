import { test, expect } from "../../../fixtures/fixtures";

test.describe('Dashboard', () => {

    test('Metric cards show numeric values', async ({ dashboardPage }) => {
        await dashboardPage.goTo();

        await expect(dashboardPage.metricValue('Tracked Animals')).toHaveText(/^\d+$/);
        await expect(dashboardPage.metricValue('Pending Reports')).toHaveText(/^\d+$/);
        await expect(dashboardPage.metricValue('Total Reports')).toHaveText(/^\d+$/);
    });

    test('View all link navigates to Reports', async ({ dashboardPage }) => {
        await dashboardPage.goTo();

        await dashboardPage.viewAllReportsLink.click();
        await expect(dashboardPage.page).toHaveURL('/reports');
    });
});
