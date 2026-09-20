import { test, expect } from "../../../fixtures/fixtures";

test.describe('Login form validation', () => {

    test.beforeEach(async ({ loginPage }) => {
        await loginPage.goTo();
    });

    test('Empty form does not submit', async ({ loginPage, page }) => {
        await loginPage.signInButton.click();

        await expect(page).toHaveURL('/login');
        await expect.poll(() => loginPage.emailInput.evaluate((el: HTMLInputElement) => el.validity.valueMissing)).toBe(true);
    });

    test('Password is required', async ({ loginPage, page }) => {
        await loginPage.emailInput.fill('viewer@wildtracker.pl');
        await loginPage.signInButton.click();

        await expect(page).toHaveURL('/login');
        await expect.poll(() => loginPage.passwordInput.evaluate((el: HTMLInputElement) => el.validity.valueMissing)).toBe(true);
    });

    test('Create account link opens the register page', async ({ loginPage, page }) => {
        await loginPage.createAccountButton.click();
        await expect(page).toHaveURL('/register');
    });
});
