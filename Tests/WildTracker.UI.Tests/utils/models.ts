export type CreateAnimalFields = {
    identifier: string;
    name: string;
    species?: string;
    healthStatus?: string;
    description?: string;
};

export type CreateReportFields = {
    animalId: string;
    region: string;
    observedAtUtc?: string;
    reportType?: string;
    source?: string;
    latitude?: number;
    longitude?: number;
    forestDistrict?: string;
    description?: string;
};