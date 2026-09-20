import { test, expect } from "../../../fixtures/fixtures";

test.describe('Session handling', () => {

    test('Invalid token sends the user back to login and clears the session', async ({ reportsPage }) => {
        const page = reportsPage.page;
        await page.evaluate(() => localStorage.setItem('wt_token', 'not-a-valid-token'));

        await reportsPage.goTo();

        await expect(page).toHaveURL('/login');
        expect(await page.evaluate(() => localStorage.getItem('wt_token'))).toBeNull();
    });
});
