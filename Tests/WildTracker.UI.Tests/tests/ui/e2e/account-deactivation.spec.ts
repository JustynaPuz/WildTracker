import { test, expect } from "../../../fixtures/fixtures";
import { RegisterPage } from "../../../pages/RegisterPage";
import { LoginPage } from "../../../pages/LoginPage";
import { UsersPage } from "../../../pages/UsersPage";
import { NavBar } from "../../../components/NavBar";
import { buildRegisterFields } from "../../../factories/userFactory";

test.describe('E2E: account deactivation', () => {

    test('A deactivated user cannot sign in until an Admin reactivates the account', async ({ page, pageAs }) => {
        const user = buildRegisterFields();

        const registerPage = new RegisterPage(page);
        await registerPage.goTo();
        await registerPage.register(user);
        await expect(page).toHaveURL('/dashboard');
        await new NavBar(page).signOutButton.click();
        await expect(page).toHaveURL('/login');

        // Admin deactivates the new account
        const adminUsers = new UsersPage(await pageAs('Admin'));
        await adminUsers.goTo();
        const userRow = await adminUsers.findUserRow(user.email);
        await adminUsers.toggleStatus(user.email);
        await expect(userRow).toContainText('Inactive');

        // the user is refused with the same message as for wrong credentials
        const loginPage = new LoginPage(page);
        await loginPage.login(user.email, user.password);
        await expect(loginPage.invalidEmailPasswordMessage).toBeVisible();
        await expect(page).toHaveURL('/login');

        // after reactivation the same credentials work again
        await adminUsers.toggleStatus(user.email);
        await expect(userRow).not.toContainText('Inactive');
        await loginPage.login(user.email, user.password);
        await expect(page).toHaveURL('/dashboard');
        await expect(page.getByText('(Viewer)')).toBeVisible();
    });
});
