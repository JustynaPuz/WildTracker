import { test, expect } from "../../../fixtures/fixtures";

test.describe('Unknown address', () => {

    test('Shows a not found page with a way back', async ({ authenticatedPage }) => {
        await authenticatedPage.goto('/no-such-page');

        await expect(authenticatedPage.getByRole('heading', { name: 'Page not found' })).toBeVisible();
        await authenticatedPage.getByRole('link', { name: 'Go to dashboard' }).click();
        await expect(authenticatedPage).toHaveURL('/dashboard');
    });
});
