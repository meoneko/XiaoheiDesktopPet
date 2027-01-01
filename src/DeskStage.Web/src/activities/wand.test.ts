import { describe, expect, it, vi } from 'vitest';
import { TeaserWandBT } from '../../kurocat/src/teaserWandBT';
import type { TeaserWandVisualState } from '../../kurocat/src/teaserWandTypes';
import type { WandView } from '../hostBridge';
import { fakeDocument, FakeElement } from './fakeDom';
import { open, type WandDesk } from './wand';
import { boundsOf, centreOf, isOverBar } from './wandScene';

vi.mock('../../kurocat/src/teaserWandVfx', () => ({
  TeaserWandComicVfx: class {
    mount() {}
    step() {}
    unmount() {}
  },
}));

const FRAME = 1 / 60;
const VIEW: WandView =
  { areaWidth: 1920, areaHeight: 1040, left: 1400, top: 600, width: 420, height: 440, pointer: null };

describe('teaser wand', () => {
  it('counts the cat as the middle of its window and holds the whole window on the screen', () => {
    expect(centreOf(VIEW)).toEqual({ x: 1610, y: 820 });
    expect(boundsOf(VIEW)).toEqual({ minX: 210, maxX: 1710, minY: 220, maxY: 820 });
    expect(isOverBar(VIEW, { x: 1610, y: 1020 })).toBe(true);
    expect(isOverBar(VIEW, { x: 1610, y: 820 })).toBe(false);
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

  it('moves the window after the pointer and leaves the cat and keyboard as before when closed in a pounce', () => {
    vi.stubGlobal('document', fakeDocument);
    let hook: ((dt: number) => void) | null = null;
    let isKeyboardHidden = false;
    let visuals: TeaserWandVisualState | undefined;
    const places: { x: number; y: number }[] = [];
    const desk: WandDesk = {
      engine: {
        privacyMode: false,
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
      move: (x, y) => places.push({ x, y }),
      exit: () => {},
    };
    const container = new FakeElement();
    const activity = open(container as unknown as HTMLElement, desk);

    for (let frame = 0; (frame < 3000) && ((visuals?.btState !== 'pounce') || (places.length < 5)); frame++) {
      desk.listener!.view({ ...VIEW, pointer: { x: 700 + 500 * Math.sin(frame / 12), y: 300 } });
      hook!(FRAME);
    }
    expect(visuals?.btState).toBe('pounce');
    expect(isKeyboardHidden).toBe(true);
    for (const { x, y } of places) {
      expect(x >= 0 && x <= VIEW.areaWidth - VIEW.width && y >= 0 && y <= VIEW.areaHeight - VIEW.height).toBe(true);
    }

    activity.close();

    expect(hook).toBeNull();
    expect(desk.listener).toBeUndefined();
    expect(isKeyboardHidden).toBe(false);
    expect(visuals?.active).toBe(false);
    expect(container.children).toHaveLength(0);
    vi.unstubAllGlobals();
  });
});
