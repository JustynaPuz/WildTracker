import { test, expect } from "../../../fixtures/fixtures";
import { RegisterPage } from "../../../pages/RegisterPage";
import { buildRegisterFields } from "../../../factories/userFactory";

test.describe('Register', () => {

    test('New user registers and lands on dashboard as Viewer', async ({ page }) => {
        const registerPage = new RegisterPage(page);

        await registerPage.goTo();
        await registerPage.register(buildRegisterFields());

        await expect(page).toHaveURL('/dashboard');
        await expect(page.getByText('(Viewer)')).toBeVisible();
    });

    test('Mismatched passwords show an error', async ({ page }) => {
        const registerPage = new RegisterPage(page);

        await registerPage.goTo();
        await registerPage.register(buildRegisterFields({ confirm: 'DifferentPass123!' }));

        await expect(page).toHaveURL('/register');
        await expect(registerPage.errorMessage('Passwords do not match.')).toBeVisible();
    });
});
