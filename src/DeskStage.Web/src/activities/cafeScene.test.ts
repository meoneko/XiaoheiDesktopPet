import { describe, expect, it, vi } from 'vitest';
import { CatCafeController3D } from '../../kurocat/src/catCafe3d';
import { createDefaultCafeState } from '../../kurocat/src/catCafeTypes';

// The brewing rules of the patched scene, on a scene that draws nothing.
function brewing(overrides: object = {}) {
  return Object.assign(Object.create(CatCafeController3D.prototype), {
    active: true,
    paused: false,
    disposed: false,
    interactiveLattePaused: false,
    isPrivacyActive: () => false,
    persisted: createDefaultCafeState(),
    phase: 'grinding',
    phaseTime: 1,
    boostGlow: 0,
    glyphs: [],
    ...overrides,
  }) as { phaseTime: number; onTypingActivity(): void; stepFrame(dt: number): void };
}

describe('cafe brewing', () => {
  it('speeds up by 0.08 seconds for each key typed', () => {
    const scene = brewing();

    scene.onTypingActivity();
    scene.onTypingActivity();

    expect(scene.phaseTime).toBeCloseTo(1.16);
  });

  it.each([
    { isPrivacyActive: () => true },
    { paused: true },
    { interactiveLattePaused: true },
    { phase: 'waiting' },
  ])('takes no key behind the shield, while paused, while drawing or with the tray full: %o', (state) => {
    const scene = brewing(state);

    scene.onTypingActivity();

    expect(scene.phaseTime).toBe(1);
  });

  it('lets no time pass while a fullscreen app is in front', () => {
    const isPrivacyActive = vi.fn(() => false);
    const scene = brewing({ paused: true, isPrivacyActive });

    scene.stepFrame(0.05);

    expect(scene.phaseTime).toBe(1);
    expect(isPrivacyActive).not.toHaveBeenCalled();
  });
});
