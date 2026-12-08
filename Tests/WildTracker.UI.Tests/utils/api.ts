import { APIRequestContext, APIResponse, request } from "@playwright/test";
import { CREDENTIALS, Role } from "./credentials";
import { CreateAnimalFields, CreateReportFields } from "./models";

const API_URL = "http://localhost:5000/api/";
// API rejects observation times ahead of its own clock, which can lag ours slightly
const OBSERVED_AT_MARGIN_MS = 5 * 60 * 1000;

async function assertOk(response: APIResponse, action: string): Promise<void> {
    if (!response.ok()) {
        throw new Error(`${action} failed: ${response.status()} ${await response.text()}`);
    }
}

export class ApiHelper {

    private constructor(private readonly ctx: APIRequestContext) {}

    static async create(role: Role): Promise<ApiHelper> {

        const unauthorizedRequest = await request.newContext({baseURL: API_URL});
        const response = await unauthorizedRequest.post('auth/login', {data: CREDENTIALS[role]})
        await assertOk(response, `Login as ${role}`);
        const { token } = await response.json();
        await unauthorizedRequest.dispose();
        const authorizedContext = await request.newContext({baseURL: API_URL, extraHTTPHeaders: {Authorization: `Bearer ${token}`}});
        return new ApiHelper(authorizedContext); 

    }

    async createAnimal(fields: CreateAnimalFields): Promise<string> {
        const response = await this.ctx.post('animals', {
            data: {
            identifier: fields.identifier,
            name: fields.name,
            species: fields.species ?? 'Wolf',
            healthStatus: fields.healthStatus ?? 'Healthy',
            description: fields.description ?? 'This is description'
            },
        });
        await assertOk(response, 'Create animal');
        const {id} = await response.json();
        return id; 

    }

    async deleteAnimal(id: string) {
        const response = await this.ctx.delete(`animals/${id}`);
        await assertOk(response, 'Delete animal');
    }

    async createReport(fields: CreateReportFields): Promise<string> {
        const response = await this.ctx.post('reports', {
            data: {
                animalId: fields.animalId,
                observedAtUtc: fields.observedAtUtc ?? new Date(Date.now() - OBSERVED_AT_MARGIN_MS).toISOString(),
                reportType: fields.reportType ?? 'Sighting',
                source: fields.source ?? 'Manual',
                latitude: fields.latitude ?? 1.2345,
                longitude: fields.longitude ?? 6.789,
                region: fields.region,
                forestDistrict: fields.forestDistrict,
                description: fields.description,
            },
        });
        await assertOk(response, 'Create report');
        const { id } = await response.json();
        return id;
    }

    async deleteReport(id: string) {
        const response = await this.ctx.delete(`reports/${id}`);
        await assertOk(response, 'Delete report');
    }

    async approveReport(id: string) {
        const response = await this.ctx.post(`reports/${id}/approve`);
        await assertOk(response, 'Approve report');
    }

    async rejectReport(id: string) {
        const response = await this.ctx.post(`reports/${id}/reject`);
        await assertOk(response, 'Reject report');
    }

    async resolveReport(id: string) {
        const response = await this.ctx.post(`reports/${id}/resolve`);
        await assertOk(response, 'Resolve report');
    }

    async addNote(reportId: string, content: string): Promise<string> {
        const response = await this.ctx.post(`reports/${reportId}/notes`, { data: { content } });
        await assertOk(response, 'Add note');
        const { id } = await response.json();
        return id;
    }

    async findAnimalIdByName(name: string): Promise<string> {
        const response = await this.ctx.get('animals/search', { params: { searchTerm: name } });
        await assertOk(response, 'Search animals');
        const { items } = await response.json();
        const animal = items.find((a: { name: string }) => a.name === name);
        if (!animal) {
            throw new Error(`Animal with name '${name}' not found`);
        }
        return animal.id;
    }

    async getReport(id: string): Promise<{ observedAtUtc: string }> {
        const response = await this.ctx.get(`reports/${id}`);
        await assertOk(response, 'Get report');
        return response.json();
    }

    async findReportIds(animalId: string): Promise<string[]> {
        const response = await this.ctx.get('reports', { params: { animalId, pageSize: 100 } });
        await assertOk(response, 'Search reports');
        const { items } = await response.json();
        return items.map((r: { id: string }) => r.id);
    }

    async dispose() {
        await this.ctx.dispose();
    }
}