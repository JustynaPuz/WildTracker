import { test, expect } from "@playwright/test";
import { CREDENTIALS } from "../../../utils/credentials";

test.describe('API behind the frontend proxy', () => {

    test('Links keep the address and port the client used', async ({ request, baseURL }) => {
        const login = await request.post('/api/auth/login', { data: CREDENTIALS.Viewer });
        const { token } = await login.json();

        const response = await request.get('/api/reports?pageSize=1', {
            headers: { Authorization: `Bearer ${token}` },
        });
        const { links } = await response.json();

        expect(links.length).toBeGreaterThan(0);
        for (const link of links) {
            expect(link.href).toContain(`${baseURL}/api/`);
        }
    });
});
