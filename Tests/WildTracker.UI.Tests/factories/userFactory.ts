import { RegisterFields } from '../pages/RegisterPage';
import { generateTestEmail } from '../utils/testData';

const DEFAULT_PASSWORD = 'TestPass123!';

/** New account data; passwords match by default, override `confirm` to test a mismatch. */
export function buildRegisterFields(overrides: Partial<RegisterFields> = {}): RegisterFields {
    return {
        firstName: 'E2E',
        lastName: 'Test',
        email: generateTestEmail(),
        password: DEFAULT_PASSWORD,
        confirm: DEFAULT_PASSWORD,
        ...overrides,
    };
}
