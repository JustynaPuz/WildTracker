import { Locator, Page } from '@playwright/test';

export type RegisterFields = {
    firstName: string;
    lastName: string;
    email: string;
    password: string;
    confirm: string;
};

export class RegisterPage {
    readonly page: Page;
    readonly firstNameInput: Locator;
    readonly lastNameInput: Locator;
    readonly emailInput: Locator;
    readonly passwordInput: Locator;
    readonly confirmPasswordInput: Locator;
    readonly createAccountButton: Locator;
    readonly signInLink: Locator;

    constructor(page: Page) {
        this.page = page;
        this.firstNameInput = page.getByLabel('First Name');
        this.lastNameInput = page.getByLabel('Last Name');
        this.emailInput = page.getByLabel('Email');
        // "Password" is a substring of "Confirm Password" — needs exact.
        this.passwordInput = page.getByLabel('Password', { exact: true });
        this.confirmPasswordInput = page.getByLabel('Confirm Password');
        this.createAccountButton = page.getByRole('button', { name: 'Create account' });
        this.signInLink = page.getByRole('link', { name: 'Sign in' });
    }

    public async goTo() {
        await this.page.goto('/register');
    }

    public async register(fields: RegisterFields) {
        await this.firstNameInput.fill(fields.firstName);
        await this.lastNameInput.fill(fields.lastName);
        await this.emailInput.fill(fields.email);
        await this.passwordInput.fill(fields.password);
        await this.confirmPasswordInput.fill(fields.confirm);
        await this.createAccountButton.click();
    }

    public errorMessage(text: string): Locator {
        return this.page.getByText(text);
    }
}
