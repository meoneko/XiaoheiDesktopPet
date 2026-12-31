import { PerspectiveCamera } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { TeaserWandBT } from '../../kurocat/src/teaserWandBT';
import type { TeaserWandVisualState } from '../../kurocat/src/teaserWandTypes';
import { fakeDocument, FakeElement } from './fakeDom';
import { open, type WandDesk } from './wand';
import { clampCat, SCREEN, toArea, toScreen } from './wandScene';

vi.mock('../../kurocat/src/teaserWandVfx', () => ({
  TeaserWandComicVfx: class {
    mount() {}
    step() {}
    unmount() {}
  },
}));

const AREA = { width: 860, height: 560 };
const FRAME = 1 / 60;

describe('teaser wand', () => {
  it('counts a point of the window as the same point of a screen twice as large', () => {
    expect(toScreen({ x: 430, y: 560 }, AREA)).toEqual({ x: SCREEN.width / 2, y: SCREEN.height });
    expect(toArea(toScreen({ x: 100, y: 200 }, AREA), AREA)).toEqual({ x: 100, y: 200 });
    // The cat is held so that all of it stays in the window.
    const corner = toArea(clampCat({ x: -500, y: 5000 }), AREA);
    expect(corner.x).toBeGreaterThan(90);
    expect(corner.y).toBeLessThan(AREA.height - 100);
  });

  it('ends a sulk that has been waved at for as long as the limit', () => {
    const cat = { x: 200, y: 900 };
    const wave = (maxSulkSec: number) => {
      // A random number of 0 opens the game with a sulk.
      const rules = new TeaserWandBT(cat, {}, { maxSulkSec }, () => 0);
      for (let frame = 0; frame < 2.5 / FRAME; frame++) {
        // Far from the cat and slow, which breaks a sulk the slowest.
        rules.tick({ x: 1600 + (frame % 2) * 2, y: 100 }, cat, FRAME);
      }
      return rules.bb.watchMode;
    };

    expect(wave(Infinity)).toBe('aloof');
    expect(wave(2)).toBe('focused');
  });

  it('leaves the cat, camera and keyboard as before when closed in the middle of a pounce', () => {
    vi.stubGlobal('document', fakeDocument);
    const camera = new PerspectiveCamera(22, AREA.width / AREA.height, 0.1, 100);
    camera.position.set(0, 1, 8);
    let hook: ((dt: number) => void) | null = null;
    let isKeyboardHidden = false;
    let visuals: TeaserWandVisualState | undefined;
    const desk: WandDesk = {
      engine: {
        privacyMode: false,
        hitTargets: { camera } as unknown as WandDesk['engine']['hitTargets'],
        setExternalRenderHook: (next) => {
          hook = next;
        },
        setDeskPeripheralsHidden: (isHidden) => {
          isKeyboardHidden = isHidden;
        },
        setTeaserWandVisuals: (next) => {
          visuals = next;
        },
      },
      sound: () => 0,
      exit: () => {},
    };
    const container = new FakeElement();
    const activity = open(container as unknown as HTMLElement, desk);
    const layer = container.byClass('wand-area')!;
    Object.assign(layer, { clientWidth: AREA.width, clientHeight: AREA.height });

    for (let frame = 0; (frame < 3000) && (visuals?.btState !== 'pounce'); frame++) {
      layer.emit('pointermove', { clientX: 430 + 300 * Math.sin(frame / 12), clientY: 200 });
      hook!(FRAME);
    }
    expect(visuals?.btState).toBe('pounce');
    expect(isKeyboardHidden).toBe(true);
    expect(camera.view?.enabled).toBe(true);

    activity.close();

    expect(hook).toBeNull();
    expect(isKeyboardHidden).toBe(false);
    expect(camera.view?.enabled).toBeFalsy();
    expect(visuals?.active).toBe(false);
    expect(container.children).toHaveLength(0);
    vi.unstubAllGlobals();
  });
});
