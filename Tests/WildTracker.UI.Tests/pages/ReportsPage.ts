import { Locator, Page, expect } from '@playwright/test';
import { NavBar } from '../components/NavBar';

export type CreateReportFields = {
    animalName: string;
    observedAt?: string;
    reportType?: string;
    source?: string;
    latitude?: number;
    longitude?: number;
    region?: string;
    forestDistrict?: string;
    description?: string;
};

export type EditReportFields = {
    observedAt?: string;
    reportType?: string;
    source?: string;
    latitude?: number;
    longitude?: number;
    region?: string;
    forestDistrict?: string;
    description?: string;
};

export class ReportsPage {
    readonly page: Page;
    readonly nav: NavBar;

    // filters
    readonly animalFilterInput: Locator;
    readonly speciesFilter: Locator;
    readonly statusFilter: Locator;
    readonly fromFilter: Locator;
    readonly toFilter: Locator;
    readonly clearFiltersButton: Locator;

    // create form
    readonly newReportButton: Locator;
    readonly createAnimalSelect: Locator;
    readonly createObservedAt: Locator;
    readonly createReportType: Locator;
    readonly createSource: Locator;
    readonly createLatitude: Locator;
    readonly createLongitude: Locator;
    readonly createRegion: Locator;
    readonly createForestDistrict: Locator;
    readonly createDescription: Locator;
    readonly saveReportButton: Locator;
    readonly cancelReportButton: Locator;

    // table
    readonly reportsTable: Locator;
    readonly prevButton: Locator;
    readonly nextButton: Locator;

    // edit form
    readonly editObservedAt: Locator;
    readonly editReportType: Locator;
    readonly editSource: Locator;
    readonly editLatitude: Locator;
    readonly editLongitude: Locator;
    readonly editRegion: Locator;
    readonly editForestDistrict: Locator;
    readonly editDescription: Locator;
    readonly saveEditButton: Locator;

    constructor(page: Page) {
        this.page = page;
        this.nav = new NavBar(page);

        this.animalFilterInput = page.getByLabel('Animal', { exact: true });
        this.speciesFilter = page.getByLabel('Species');
        this.statusFilter = page.getByLabel('Status');
        this.fromFilter = page.getByLabel('From');
        this.toFilter = page.getByLabel('To');
        this.clearFiltersButton = page.getByRole('button', { name: 'Clear filters' });

        this.newReportButton = page.getByRole('button', { name: 'New Report' });

        this.createAnimalSelect = page.locator('form').getByLabel('Animal *');
        this.createObservedAt = page.locator('form').getByLabel('Observed At *');
        this.createReportType = page.locator('form').getByLabel('Report Type');
        this.createSource = page.locator('form').getByLabel('Source');
        this.createLatitude = page.locator('form').getByLabel('Latitude *');
        this.createLongitude = page.locator('form').getByLabel('Longitude *');
        this.createRegion = page.locator('form').getByLabel('Region');
        this.createForestDistrict = page.locator('form').getByLabel('Forest District');
        this.createDescription = page.locator('form').getByLabel('Description');
        this.saveReportButton = page.locator('form').getByRole('button', { name: 'Save' });
        this.cancelReportButton = page.locator('form').getByRole('button', { name: 'Cancel' });

        this.reportsTable = page.getByRole('table');
        this.prevButton = page.getByRole('button', { name: 'Prev' });
        this.nextButton = page.getByRole('button', { name: 'Next' });

        this.editObservedAt = this.reportsTable.getByLabel('Observed At');
        this.editReportType = this.reportsTable.getByLabel('Report Type');
        this.editSource = this.reportsTable.getByLabel('Source');
        this.editLatitude = this.reportsTable.getByLabel('Latitude');
        this.editLongitude = this.reportsTable.getByLabel('Longitude');
        this.editRegion = this.reportsTable.getByLabel('Region');
        this.editForestDistrict = this.reportsTable.getByLabel('Forest District');
        this.editDescription = this.reportsTable.getByLabel('Description');
        this.saveEditButton = this.reportsTable.getByRole('button', { name: 'Save' });
    }

    public async goTo() {
        await this.page.goto('/reports');
    }

    public async createReport(fields: CreateReportFields) {
        await this.newReportButton.click();

        await this.createAnimalSelect.selectOption({ label: fields.animalName });
        if (fields.observedAt !== undefined) {
            await this.createObservedAt.fill(fields.observedAt);
        }
        if (fields.reportType !== undefined) {
            await this.createReportType.selectOption(fields.reportType);
        }
        if (fields.source !== undefined) {
            await this.createSource.selectOption(fields.source);
        }
        if (fields.latitude !== undefined) {
            await this.createLatitude.fill(String(fields.latitude));
        }
        if (fields.longitude !== undefined) {
            await this.createLongitude.fill(String(fields.longitude));
        }
        if (fields.region !== undefined) {
            await this.createRegion.fill(fields.region);
        }
        if (fields.forestDistrict !== undefined) {
            await this.createForestDistrict.fill(fields.forestDistrict);
        }
        if (fields.description !== undefined) {
            await this.createDescription.fill(fields.description);
        }

        await this.saveReportButton.click();
    }

    public async getReportRowByAnimal(animalName: string): Promise<Locator> {
        await this.animalFilterInput.fill(animalName);
        return this.page.getByRole('row').filter({
            has: this.page.getByRole('cell', { name: animalName, exact: true }),
        });
    }

    /** Like getReportRowByRegion, but fails unless the row is on screen: the anchor for "cannot see X" checks. */
    public async visibleReportRow(region: string): Promise<Locator> {
        const row = await this.getReportRowByRegion(region);
        await expect(row.first()).toBeVisible();
        return row;
    }

    public async getReportRowByRegion(region: string): Promise<Locator> {
        return this.page.getByRole('row').filter({
            has: this.page.getByRole('cell', { name: region }),
        });
    }

    public firstDataRow(): Locator {
        return this.page.locator('tbody').getByRole('row').first();
    }

    public async editReport(region: string, fields: EditReportFields) {
        const row = await this.getReportRowByRegion(region);
        await row.getByRole('button', { name: 'Edit' }).click();

        if (fields.observedAt !== undefined) {
            await this.editObservedAt.fill(fields.observedAt);
        }
        if (fields.reportType !== undefined) {
            await this.editReportType.selectOption(fields.reportType);
        }
        if (fields.source !== undefined) {
            await this.editSource.selectOption(fields.source);
        }
        if (fields.latitude !== undefined) {
            await this.editLatitude.fill(String(fields.latitude));
        }
        if (fields.longitude !== undefined) {
            await this.editLongitude.fill(String(fields.longitude));
        }
        if (fields.region !== undefined) {
            await this.editRegion.fill(fields.region);
        }
        if (fields.forestDistrict !== undefined) {
            await this.editForestDistrict.fill(fields.forestDistrict);
        }
        if (fields.description !== undefined) {
            await this.editDescription.fill(fields.description);
        }

        await this.saveEditButton.click();
    }

    public async approveReport(region: string) {
        const row = await this.getReportRowByRegion(region);
        await row.getByRole('button', { name: 'Approve' }).click();
    }

    public async rejectReport(region: string) {
        const row = await this.getReportRowByRegion(region);
        await row.getByRole('button', { name: 'Reject' }).click();
    }

    public async resolveReport(region: string) {
        const row = await this.getReportRowByRegion(region);
        await row.getByRole('button', { name: 'Resolve' }).click();
    }

    public notesPanel(): Locator {
        // the notes panel is the only full-width (colspan) row, and unlike the
        // "Add a note" input it also exists for read-only roles
        return this.page.getByRole('row').filter({
            has: this.page.locator('td[colspan="7"]'),
        });
    }

    /** A note card is the parent of the wrapper div around its text (read mode only). */
    public noteCard(content: string): Locator {
        return this.notesPanel().getByText(content, { exact: true }).locator('xpath=../..');
    }

    public async openNotes(region: string) {
        const row = await this.getReportRowByRegion(region);
        await row.getByRole('button', { name: 'Notes', exact: true }).click();
    }

    public async addNote(content: string) {
        await this.notesPanel().getByPlaceholder('Add a note…').fill(content);
        await this.notesPanel().getByRole('button', { name: 'Add', exact: true }).click();
    }

    public async editNote(oldContent: string, newContent: string) {
        await this.noteCard(oldContent).getByRole('button', { name: 'Edit' }).click();
        await this.notesPanel().locator('textarea').fill(newContent);
        await this.notesPanel().getByRole('button', { name: 'Save' }).click();
    }

    public async deleteNote(content: string) {
        this.page.once('dialog', dialog => dialog.accept());
        await this.noteCard(content).getByRole('button', { name: 'Delete' }).click();
    }

    public async deleteReport(region: string) {
        this.page.once('dialog', dialog => dialog.accept());
        const row = await this.getReportRowByRegion(region);
        await row.getByRole('button', { name: 'Delete' }).click();
    }
}
