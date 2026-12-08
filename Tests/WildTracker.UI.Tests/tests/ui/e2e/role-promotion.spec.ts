import { test, expect } from "../../../fixtures/fixtures";
import { RegisterPage } from "../../../pages/RegisterPage";
import { LoginPage } from "../../../pages/LoginPage";
import { ReportsPage } from "../../../pages/ReportsPage";
import { UsersPage } from "../../../pages/UsersPage";
import { buildRegisterFields } from "../../../factories/userFactory";
import { generateTestRegion } from "../../../utils/testData";

// seeded animal, as in report-lifecycle.spec.ts
const ANIMAL_NAME = 'African Leopard Kruger M1';

test.describe('E2E: role promotion', () => {

    test('A new Viewer cannot report sightings until an Admin promotes them to Ranger', async ({ page, pageAs }) => {
        const user = buildRegisterFields();
        const region = generateTestRegion();

        // a freshly registered account is a read-only Viewer
        const registerPage = new RegisterPage(page);
        await registerPage.goTo();
        await registerPage.register(user);
        await expect(page).toHaveURL('/dashboard');
        await expect(page.getByText('(Viewer)')).toBeVisible();
        const userReports = new ReportsPage(page);
        await userReports.nav.reports.click();
        await expect(userReports.reportsTable).toBeVisible();
        await expect(userReports.newReportButton).not.toBeVisible();

        // Admin promotes the account to Ranger
        const adminUsers = new UsersPage(await pageAs('Admin'));
        await adminUsers.goTo();
        const userRow = await adminUsers.findUserRow(user.email);
        await adminUsers.setRole(user.email, 'Ranger');
        // column 2 is the plain-text role (the select in "Change Role" lists every role name)
        await expect(userRow.getByRole('cell').nth(2)).toHaveText('Ranger');

        // the role is carried in the token, so it takes effect after signing in again
        await userReports.nav.signOutButton.click();
        await expect(page).toHaveURL('/login');
        await new LoginPage(page).login(user.email, user.password);
        await expect(page).toHaveURL('/dashboard');
        await expect(page.getByText('(Ranger)')).toBeVisible();

        await userReports.nav.reports.click();
        await userReports.createReport({ animalName: ANIMAL_NAME, latitude: 10.5, longitude: 20.5, region });
        await expect(await userReports.getReportRowByRegion(region)).toContainText('Pending');

        const adminReports = new ReportsPage(adminUsers.page);
        await adminReports.goTo();
        await adminReports.deleteReport(region);
        await expect(await adminReports.getReportRowByRegion(region)).not.toBeVisible();
    });
});
