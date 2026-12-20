import { test, expect } from "../../../fixtures/fixtures";

// Two different seeded users, not the shared demo/credential accounts
// (viewer@/ranger@/admin@wildtracker.pl) and not each other — tests run
// fully parallel, so sharing one row between two tests causes one test's
// reload to race the other's edit.
const ROLE_TEST_USER = 'l.bauer@bfn.de';
const ROLE_COLUMN = 2; // Name, Email, Role — the select cell also contains role text
const STATUS_TEST_USER = 'm.garcia@csic.es';

test.describe('Users management', () => {

    test('Admin can change a user role', async ({ usersPage }) => {
        await usersPage.goTo();

        // read the current role instead of assuming it, so the test
        // is self-healing if a previous run failed before restoring
        const row = await usersPage.getUserRow(ROLE_TEST_USER);
        const initialRole = await row.getByRole('combobox').inputValue() as 'Viewer' | 'Ranger' | 'Admin';
        const otherRole = initialRole === 'Viewer' ? 'Ranger' : 'Viewer';

        await usersPage.setRole(ROLE_TEST_USER, otherRole);
        await expect(row.getByRole('cell').nth(ROLE_COLUMN)).toHaveText(otherRole);

        // restore original state so other tests aren't affected
        await usersPage.setRole(ROLE_TEST_USER, initialRole);
        await expect(row.getByRole('cell').nth(ROLE_COLUMN)).toHaveText(initialRole);
    });

    test('Admin can deactivate and reactivate a user', async ({ usersPage }) => {
        await usersPage.goTo();

        await usersPage.toggleStatus(STATUS_TEST_USER);
        const row = await usersPage.getUserRow(STATUS_TEST_USER);
        await expect(row).toContainText('Inactive');

        // restore original state
        await usersPage.toggleStatus(STATUS_TEST_USER);
        await expect(row).toContainText('Active');
    });
});

for (const role of ['Viewer', 'Ranger'] as const) {
    test.describe(`Users access control: ${role}`, () => {
        test.use({ role });

        test('Navigating directly to /users is redirected and shows no user data', async ({ authenticatedPage }) => {
            await authenticatedPage.goto('/users');
            await expect(authenticatedPage).toHaveURL('/dashboard');
            await expect(authenticatedPage.getByRole('heading', { name: 'Dashboard', exact: true })).toBeVisible();
            await expect(authenticatedPage.getByText(ROLE_TEST_USER)).not.toBeVisible();
        });
    });
}
