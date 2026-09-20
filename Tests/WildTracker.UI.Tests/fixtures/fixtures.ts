import {test as base, expect, Page, BrowserContext} from '@playwright/test';
import {LoginPage} from '../pages/LoginPage';
import { AnimalPage } from '../pages/AnimalPage';
import { Role } from '../utils/credentials';
import { DashboardPage } from '../pages/DashboardPage';
import { ReportsPage } from '../pages/ReportsPage';
import { StatsPage } from '../pages/StatsPage';
import { UsersPage } from '../pages/UsersPage';
import { MapPage } from '../pages/MapPage';
import { ApiHelper } from '../utils/api';
import { CreateAnimalFields, CreateReportFields } from '../utils/models';
import { buildAnimal } from '../factories/animalFactory';
import { buildReport } from '../factories/reportFactory';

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
    pageAs: (role: Role) => Promise<Page>;
    api: ApiHelper;
    adminApi: ApiHelper;
    seededAnimal: SeededAnimal;
    seededReport: SeededReport;
}

export type SeededAnimal = { animal: Required<CreateAnimalFields>; animalId: string };
export type SeededReport = SeededAnimal & { report: CreateReportFields; reportId: string };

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

    api: async ( {role}, use) => {
        const api = await ApiHelper.create(role);
        await use(api);
        await api.dispose();

    },

    adminApi: async ({}, use) => {
        const adminApi = await ApiHelper.create('Admin');
        await use(adminApi);
        await adminApi.dispose();
    },

    seededAnimal: async ({ adminApi }, use) => {
        const animal = buildAnimal();
        const animalId = await adminApi.createAnimal(animal);
        await use({ animal, animalId });
        await adminApi.deleteAnimal(animalId).catch(() => {});
    },

    seededReport: async ({ adminApi, seededAnimal }, use) => {
        const report = buildReport(seededAnimal.animalId);
        const reportId = await adminApi.createReport(report);
        await use({ ...seededAnimal, report, reportId });
        await adminApi.deleteReport(reportId).catch(() => {});
    },

    pageAs: async ({ browser, baseURL }, use) => {
        const contexts: BrowserContext[] = [];
        await use(async (targetRole: Role) => {
            const context = await browser.newContext({
                baseURL, storageState: `playwright/.auth/${targetRole}.json`
            });
            contexts.push(context);
            const page = await context.newPage();
            await page.goto('/dashboard');
            await expect(page).toHaveURL('/dashboard');
            return page;
        });
        for (const context of contexts) {
            await context.close();
        }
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