import { describe, expect, it } from 'vitest';
import { frameGate } from '../kurocat/src/aquariumStudio/frameGate';

function drawnPerSecond(refreshRate: number): number {
  const isDue = frameGate(30);
  let drawn = 0;
  for (let refresh = 1; refresh <= refreshRate * 10; refresh++) {
    if (isDue(5000 + (refresh * 1000) / refreshRate, false)) drawn++;
  }
  return drawn / 10;
}

describe('frameGate', () => {
  it.each([32, 48, 60, 75, 120, 144, 165])('draws about 30 a second at %i Hz', (rate) => {
    expect(drawnPerSecond(rate)).toBeGreaterThan(29);
    expect(drawnPerSecond(rate)).toBeLessThan(31);
  });

  it('draws every refresh of a display slower than that', () => {
    expect(drawnPerSecond(24)).toBe(24);
  });

  it('draws at once when forced, without drawing faster afterwards', () => {
    const isDue = frameGate(30);
    expect(isDue(1000, false)).toBe(true);
    for (let at = 1001; at < 1010; at++) expect(isDue(at, true)).toBe(true);
    expect(isDue(1020, false)).toBe(false);
    expect(isDue(1043, false)).toBe(true);
  });
});
