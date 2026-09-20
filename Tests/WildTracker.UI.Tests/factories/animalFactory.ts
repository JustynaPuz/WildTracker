import { CreateAnimalFields } from '../utils/models';
import { generateAnimalIdentifier } from '../utils/testData';
import { pickRandom } from './random';

const SPECIES = ['Wolf', 'Fox', 'Bear', 'Deer', 'Boar', 'Lynx', 'Moose', 'Bird'] as const;
const HEALTH_STATUSES = ['Healthy', 'Injured', 'Sick'] as const;

/** Random animal; pass overrides for anything the test actually asserts on. */
export function buildAnimal(overrides: Partial<CreateAnimalFields> = {}): Required<CreateAnimalFields> {
    const identifier = generateAnimalIdentifier();
    return {
        identifier,
        name: `animal-${identifier}`,
        species: pickRandom(SPECIES),
        healthStatus: pickRandom(HEALTH_STATUSES),
        description: 'created by test',
        ...overrides,
    };
}
