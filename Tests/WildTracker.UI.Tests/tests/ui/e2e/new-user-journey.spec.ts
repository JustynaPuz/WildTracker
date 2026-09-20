import { test, expect } from "../../../fixtures/fixtures";
import { RegisterPage } from "../../../pages/RegisterPage";
import { LoginPage } from "../../../pages/LoginPage";
import { AnimalPage } from "../../../pages/AnimalPage";
import { generateTestEmail } from "../../../utils/testData";

test.describe('E2E: new user journey', () => {

    test('Registers, browses as read-only Viewer, signs out and logs back in', async ({ page }) => {
        const email = generateTestEmail();
        const password = 'TestPass123!';

        const registerPage = new RegisterPage(page);
        await registerPage.goTo();
        await registerPage.register({ firstName: 'E2E', lastName: 'Journey', email, password, confirm: password });
        await expect(page).toHaveURL('/dashboard');
        await expect(page.getByText('(Viewer)')).toBeVisible();

        const animalPage = new AnimalPage(page);
        await animalPage.nav.animals.click();
        await expect(page).toHaveURL('/animals');
        await expect(animalPage.animalTable).toBeVisible();
        await expect(animalPage.addAnimalButton).not.toBeVisible();
        await expect(animalPage.nav.users).not.toBeVisible();

        await animalPage.nav.signOutButton.click();
        await expect(page).toHaveURL('/login');

        const loginPage = new LoginPage(page);
        await loginPage.login(email, password);
        await expect(page).toHaveURL('/dashboard');
        await expect(page.getByText('(Viewer)')).toBeVisible();
    });
});
