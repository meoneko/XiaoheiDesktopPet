import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { FishingSnapshot } from '../../kurocat/src/fishingTypes';
import type { FishingDesk } from '../fishingState';
import { fakeDocument, FakeElement } from './fakeDom';
import { open } from './fishing';

interface Scene {
  snapshot: FishingSnapshot;
  isOnLine: boolean;
  isDisposed: boolean;
}

const scenes: Scene[] = [];
const tanks: { isClosed: boolean; updates: number; back(): void }[] = [];

vi.mock('../../kurocat/src/fishingDesktop', () => ({
  DesktopFishingController: class {
    paused = false;
    private scene: Scene;
    private callbacks: { onSnapshotChange(snapshot: FishingSnapshot): void };
    constructor(...args: unknown[]) {
      this.scene = { snapshot: args[4] as FishingSnapshot, isOnLine: false, isDisposed: false };
      this.callbacks = args[5] as typeof this.callbacks;
      scenes.push(this.scene);
    }
    start() {
      this.callbacks.onSnapshotChange(this.scene.snapshot);
    }
    stop() {
      if (this.scene.isOnLine) {
        this.scene.isOnLine = false;
        this.scene.snapshot.fishingCasts += 1;
      }
      this.callbacks.onSnapshotChange(this.scene.snapshot);
    }
    dispose() {
      this.scene.isDisposed = true;
    }
    hasCastOnLine = () => this.scene.isOnLine;
    getSnapshot = () => this.scene.snapshot;
    setRuleMode(mode: 'focus' | 'casual') {
      this.scene.snapshot.ruleMode = mode;
      this.callbacks.onSnapshotChange(this.scene.snapshot);
    }
  },
}));

vi.mock('./aquarium', () => ({
  openAquarium: (_container: unknown, host: { back(): void }) => {
    const tank = { isClosed: false, updates: 0, back: () => host.back() };
    tanks.push(tank);
    return { update: () => tank.updates++, setPaused: () => {}, close: () => (tank.isClosed = true) };
  },
}));

const engine = { privacyMode: false, setExternalRenderHook: vi.fn(), onExternalResourcesDisposed: vi.fn() };

function openFishing() {
  const container = new FakeElement();
  const saves: Record<string, unknown>[] = [];
  const holds: boolean[] = [];
  const desk = {
    engine,
    load() {},
    save: (data: Record<string, unknown>) => saves.push(data),
    sound: () => 0,
    headItem: () => null,
    exit() {},
    holdEngine: (isHeld: boolean) => holds.push(isHeld),
  } as unknown as FishingDesk;
  const activity = open(container as unknown as HTMLElement, desk);
  desk.listener!.progress({ spent: 0, play: 'companion', catches: { koi: 1 } });
  desk.listener!.casts(5);
  const press = async (text: string) => {
    container.find(text)!.click();
    await vi.dynamicImportSettled();
  };
  return { activity, desk, saves, holds, press };
}

describe('fishing and the aquarium', () => {
  beforeEach(() => {
    vi.stubGlobal('document', fakeDocument);
    scenes.length = 0;
    tanks.length = 0;
  });

  it('switches the rule with one button that says what is on', async () => {
    const { press } = openFishing();

    await press('Tập trung');

    expect(scenes[0].snapshot.ruleMode).toBe('casual');
  });

  it('gives back the cast on the line on the way to the tank, and takes the scene and the desk down', async () => {
    const { holds, press } = openFishing();
    scenes[0].snapshot.fishingCasts -= 1;
    scenes[0].isOnLine = true;

    await press('Bể cá');

    expect(scenes[0]).toMatchObject({ isOnLine: false, snapshot: { fishingCasts: 5 } });
    expect(scenes[0].isDisposed).toBe(true);
    expect(holds).toEqual([true]);
    expect(tanks).toHaveLength(1);
  });

  it('counts the casts earned while the tank was shown when fishing starts over', async () => {
    const { desk, holds, press } = openFishing();
    await press('Bể cá');

    desk.listener!.casts(8);
    expect(scenes).toHaveLength(1);

    tanks[0].back();

    expect(tanks[0].isClosed).toBe(true);
    expect(scenes[1].snapshot.fishingCasts).toBe(8);
    expect(holds).toEqual([true, false]);
  });

  it('frees the tank when the activity closes, ten times over', async () => {
    for (let visit = 0; visit < 10; visit++) {
      const { activity, holds, press } = openFishing();
      await press('Bể cá');
      activity.close();
      expect(holds).toEqual([true, false]);
    }

    expect(tanks).toHaveLength(10);
    expect(tanks.every((tank) => tank.isClosed)).toBe(true);
    expect(scenes.every((scene) => scene.isDisposed)).toBe(true);
  });

  it('opens no tank when the activity closed before the chunk arrived', async () => {
    const { activity, press } = openFishing();

    const pressed = press('Bể cá');
    activity.close();
    await pressed;

    expect(tanks).toHaveLength(0);
  });

  it('refreshes the tank, and builds no scene, when the host data changes under it', async () => {
    const { desk, press } = openFishing();
    await press('Bể cá');

    desk.listener!.progress({});

    expect(tanks[0].updates).toBe(1);
    expect(scenes).toHaveLength(1);
  });
});
