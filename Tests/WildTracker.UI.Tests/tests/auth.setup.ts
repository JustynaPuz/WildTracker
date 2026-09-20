import {test as setup, expect} from '@playwright/test'
import { CREDENTIALS } from '../utils/credentials'
import { LoginPage } from '../pages/LoginPage'

for ( const [role, {email, password}] of Object.entries(CREDENTIALS)) {
    setup(`authenticated as ${role}`, async ({page}) => {
        const loginPage = new LoginPage(page);
        await loginPage.goTo();
        await loginPage.login(email, password);
        await expect(page).toHaveURL('/dashboard');
        await page.context().storageState({path: `playwright/.auth/${role}.json`});
    })
}
