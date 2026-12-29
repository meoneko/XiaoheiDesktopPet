import type { AccessoryLoadout } from '../kurocat/src/wardrobeTypes';

const toItem = (value: unknown) => (typeof value === 'string' ? value : null);

export function toLoadout(outfit: unknown): AccessoryLoadout {
  const { head, face, neck, headset } = (outfit ?? {}) as Record<string, unknown>;
  return { headTop: toItem(head), face: toItem(face), neck: toItem(neck), headset: headset === 'headphones' };
}
