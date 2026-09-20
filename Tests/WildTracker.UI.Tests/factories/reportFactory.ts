import { CreateReportFields } from '../utils/models';
import { generateTestRegion } from '../utils/testData';
import { randomBetween } from './random';

/** Report for an existing animal; region is unique so the row can be found in the UI. */
export function buildReport(animalId: string, overrides: Partial<CreateReportFields> = {}): CreateReportFields {
    return {
        animalId,
        region: generateTestRegion(),
        latitude: randomBetween(-80, 80),
        longitude: randomBetween(-170, 170),
        description: 'created by test',
        ...overrides,
    };
}
