import {test as base, expect, Page} from '@playwright/test';
import {LoginPage} from '../pages/LoginPage';
import { AnimalPage } from '../pages/AnimalPage';
import { Role } from '../utils/credentials';
import { DashboardPage } from '../pages/DashboardPage';
import { ReportsPage } from '../pages/ReportsPage';
import { StatsPage } from '../pages/StatsPage';
import { UsersPage } from '../pages/UsersPage';
import { MapPage } from '../pages/MapPage';

type MyFixtures = {
    role: Role;
    loginPage: LoginPage;
    authenticatedPage: Page;
    animalPage: AnimalPage;
    dashboardPage: DashboardPage;
    reportsPage: ReportsPage;
    statsPage: StatsPage;
    usersPage: UsersPage;
    mapPage: MapPage;
}

export const test = base.extend<MyFixtures>({role: ['Admin', {option: true}], 
    
    loginPage: async({page}, use) => {

        const loginPage = new LoginPage(page);
        await use(loginPage);
    },

    authenticatedPage: async({baseURL, role, browser}, use) => {
        const context = await browser.newContext({
            baseURL, storageState: `playwright/.auth/${role}.json`
        });
        const page = await context.newPage();
        await page.goto('/dashboard');
        await expect(page).toHaveURL("/dashboard");
        await use(page);
        await context.close();
    },

    animalPage: async ({authenticatedPage}, use) => {
        await use(new AnimalPage(authenticatedPage));
    },

    dashboardPage: async ({authenticatedPage}, use) => {
        await use(new DashboardPage(authenticatedPage));
    },

    reportsPage: async ({authenticatedPage}, use) => {
        await use(new ReportsPage(authenticatedPage));
    },

    statsPage: async ({authenticatedPage}, use) => {
        await use(new StatsPage(authenticatedPage));
    },

    usersPage: async ({authenticatedPage}, use) => {
        await use(new UsersPage(authenticatedPage));
    },

    mapPage: async ({authenticatedPage}, use) => {
        await use(new MapPage(authenticatedPage));
    }

});
export {expect};