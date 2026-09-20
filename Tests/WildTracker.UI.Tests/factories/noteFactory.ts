import { pickRandom } from './random';

const NOTES = [
    'tracks found near the river',
    'animal seen with cubs',
    'sighting confirmed on site',
    'camera trap photo attached',
    'unusual behaviour observed',
] as const;

/** Unique note text (suffix makes it findable even if the same phrase repeats). */
export function buildNoteContent(): string {
    return `${pickRandom(NOTES)} ${Date.now()}-${Math.floor(Math.random() * 1000)}`;
}
