import { test, expect } from "@playwright/test";

const PROTECTED_PATHS = ['/dashboard', '/animals', '/reports', '/map', '/stats', '/users'];

test.describe('Protected routes', () => {
    for (const path of PROTECTED_PATHS) {
        test(`Unauthenticated visit to ${path} redirects to login`, async ({ page }) => {
            await page.goto(path);
            await expect(page).toHaveURL('/login');
        });
    }
});
