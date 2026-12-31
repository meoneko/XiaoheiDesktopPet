import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { CafePersistedState } from '../../kurocat/src/catCafeTypes';
import type { CafeDesk } from '../cafeState';
import { open } from './cafe';
import { fakeDocument, FakeElement } from './fakeDom';

interface Scene {
  persisted: CafePersistedState;
  paused: boolean;
  hideBeret: boolean;
  typed: number;
  isDisposed: boolean;
  sound?: [number, boolean];
  onPersist?: () => void;
}

const scenes: Scene[] = [];
let isStudioOpen = false;

vi.mock('../../kurocat/src/catCafe3d', () => ({
  CatCafeController3D: class {
    paused = false;
    hideBeret = false;
    typed = 0;
    isDisposed = false;
    sound?: [number, boolean];
    onPersist?: () => void;
    persisted: CafePersistedState;
    audio = {
      setVolume: (volume: number, isMuted: boolean) => (this.sound = [volume, isMuted]),
      playPourDrop: () => {},
    };
    constructor(_engine: unknown, _hud: unknown, persisted: CafePersistedState) {
      this.persisted = persisted;
      scenes.push(this);
    }
    start() {}
    onTypingActivity() {
      this.typed += 1;
    }
    getSnapshot() {
      const drink = { name: 'Latte chân mèo' };
      return { phase: 'grinding', progress: 0.5, currentDrink: drink, todayCups: this.persisted.todayCups, ambientMode: 'off' };
    }
    dispose() {
      this.isDisposed = true;
    }
  },
}));

vi.mock('../../kurocat/src/catCafeLatteArt', () => ({
  LatteArtStudioOverlay: class {
    close() {
      isStudioOpen = false;
    }
  },
}));

const engine = { privacyMode: false, setExternalRenderHook: vi.fn(), onExternalResourcesDisposed: vi.fn() };

function openCafe(section: Record<string, unknown> = {}) {
  const container = new FakeElement();
  const saves: Record<string, unknown>[] = [];
  let level = 0.4;
  const desk = {
    engine,
    load() {},
    save: (data: Record<string, unknown>) => saves.push(data),
    sound: () => level,
    headItem: () => 'santa-hat',
    exit() {},
  } as unknown as CafeDesk;
  const activity = open(container as unknown as HTMLElement, desk);
  desk.listener!.progress(section);
  return { activity, container, desk, saves, mute: () => (level = 0) };
}

describe('cafe activity', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date(2026, 11, 31, 23, 59, 59));
    vi.stubGlobal('document', fakeDocument);
    scenes.length = 0;
  });
  afterEach(() => {
    vi.useRealTimers();
    vi.unstubAllGlobals();
  });

  it('opens from the saved cafe and passes on each counted key', () => {
    const { desk, container, saves } = openCafe({ date: '2026-12-31', today: 2, total: 7 });

    desk.listener!.typed();

    expect(scenes[0].persisted.totalCups).toBe(7);
    expect(scenes[0].typed).toBe(1);
    expect(scenes[0].hideBeret).toBe(true);
    expect(saves).toEqual([]);
  });

  it('saves what the scene keeps, and starts today over at midnight', () => {
    const { container, saves } = openCafe({ date: '2026-12-31', today: 2, total: 7 });

    scenes[0].persisted.totalCups = 8;
    scenes[0].onPersist!();
    vi.advanceTimersByTime(2000);

    expect(saves).toHaveLength(2);
    expect(saves[1]).toMatchObject({ date: '2027-01-01', today: 0, total: 8 });
    expect(container.find('Hôm nay 0 ly')).toBeDefined();
  });

  it('starts over from the data of the host, and saves nothing while doing so', () => {
    const { desk, saves } = openCafe({ date: '2026-12-31', today: 2, total: 7 });

    desk.listener!.progress({});

    expect(scenes[0].isDisposed).toBe(true);
    expect(scenes[1].persisted.totalCups).toBe(0);
    expect(saves).toEqual([]);
  });

  it('is silent and stopped while paused, and follows the effects channel', () => {
    const { activity, desk, mute } = openCafe();
    expect(scenes[0].sound).toEqual([0.4, false]);

    activity.pause();
    expect(scenes[0].paused).toBe(true);
    expect(scenes[0].sound).toEqual([0.4, true]);
    activity.resume();
    expect(scenes[0].sound).toEqual([0.4, false]);

    mute();
    desk.listener!.sound();
    expect(scenes[0].sound).toEqual([0, true]);
  });

  it('frees the scene, its timer and its elements on close', () => {
    const { activity, container, desk } = openCafe();
    isStudioOpen = true;

    activity.close();

    expect(scenes[0].isDisposed).toBe(true);
    expect(isStudioOpen).toBe(false);
    expect(engine.setExternalRenderHook).toHaveBeenLastCalledWith(null);
    expect(vi.getTimerCount()).toBe(0);
    expect(container.children).toEqual([]);
    expect(desk.listener).toBeUndefined();
  });
});
