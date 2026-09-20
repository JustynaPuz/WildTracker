function generateUniqueSuffix(): string {
    const random = Math.floor(Math.random() * 100_000);
    return `${Date.now()}-${random}`;
}

/**
 * Generates a unique animal identifier for use in E2E tests, so tests
 * never collide with data left behind by previous runs and can safely
 * run in parallel across multiple browser projects.
 */
export function generateAnimalIdentifier(): string {
    return `e2e-${generateUniqueSuffix()}`;
}

/**
 * Same idea as generateAnimalIdentifier, but for the "region" field on a
 * report — used to find a just-created report's row reliably, since an
 * animal can have multiple existing reports (region can't).
 */
export function generateTestRegion(): string {
    return `e2e-region-${generateUniqueSuffix()}`;
}

/** Unique email for tests that register a brand-new account. */
export function generateTestEmail(): string {
    return `e2e-${generateUniqueSuffix()}@wildtracker.pl`;
}
