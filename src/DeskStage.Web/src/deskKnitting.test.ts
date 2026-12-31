import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import { createKnitting } from './deskKnitting';
import { createDresser, toLoadout } from './deskOutfit';

type Reason = Parameters<NonNullable<KuroCatEngine3D['onKnittingChange']>>[1];

beforeEach(() => vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'performance'] }));
afterEach(() => vi.useRealTimers());

function open() {
  const states: object[] = [];
  const saves: object[] = [];
  const unlocked: string[] = [];
  const engine = {
    onKnittingChange: null as KuroCatEngine3D['onKnittingChange'],
    setKnittingState: (state: object) => {
      states.push(state);
    },
    stopKnitting: () => emit('stop', states.at(-1) as Record<string, unknown>),
  };
  const emit = (reason: Reason, snapshot: object) => engine.onKnittingChange?.(snapshot as never, reason);
  const knitting = createKnitting(engine, (data) => saves.push(data), (item) => unlocked.push(item));
  return { knitting, emit, states, saves, unlocked };
}

const knitted = (totalSeconds: number, scarfSeconds = 0) => ({ totalSeconds, scarfSeconds });
const saved = (hatSeconds: number, scarfSeconds = 0) => ({ hatSeconds, scarfSeconds });

describe('knitting', () => {
  it('gives the engine the stored time, and says what is locked after a clear', () => {
    const { knitting, states, saves } = open();

    knitting.adopt(saved(5400, 7));
    knitting.adopt({});

    expect(states).toEqual([
      { totalSeconds: 5400, santaHatUnlocked: true, scarfSeconds: 7, christmasScarfUnlocked: false },
      { totalSeconds: 0, santaHatUnlocked: false, scarfSeconds: 0, christmasScarfUnlocked: false },
    ]);
    expect(saves).toEqual([]);
  });

  it('saves at most every 30 seconds while knitting, and at once when it stops', () => {
    const { emit, saves } = open();

    emit('progress', knitted(2));
    vi.advanceTimersByTime(29_000);
    emit('progress', knitted(31));
    vi.advanceTimersByTime(1_000);
    emit('progress', knitted(32));
    emit('stop', knitted(33));
    emit('stop', knitted(33));

    expect(saves).toEqual([saved(2), saved(32), saved(33)]);
  });

  it('saves no more than the host takes, and nothing for what is worn', () => {
    const { emit, saves, unlocked } = open();

    emit('hat', knitted(8));
    emit('unlocked', knitted(5400.5));
    emit('stop', knitted(5500));

    expect(saves).toEqual([saved(5400)]);
    expect(unlocked).toEqual(['hat']);
  });
});

describe('dresser', () => {
  function dresser() {
    const worn = { hat: false, scarf: false, loadout: toLoadout(undefined), collar: '', crown: '' };
    const created = createDresser(
      {
        setSantaHatVisible: (visible) => {
          worn.hat = visible;
        },
        setChristmasScarfVisible: (visible) => {
          worn.scarf = visible;
        },
        setCrownVisible: (visible, variant) => {
          worn.crown = visible ? variant! : '';
        },
        setCollar: (id) => {
          worn.collar = id;
        },
      },
      {
        apply: (loadout) => {
          worn.loadout = loadout;
        },
      },
    );
    return { ...created, worn };
  }

  it('lets the engine draw the knitted items and takes the collar off for the scarf', () => {
    const { wear, worn } = dresser();

    wear(toLoadout({ head: 'santa-hat', neck: 'christmas-scarf' }));

    expect(worn).toEqual({ hat: true, scarf: true, loadout: toLoadout(undefined), collar: 'none', crown: '' });
  });

  it('lets the engine draw a crown, under a knitted hat just earned only when that is gone', () => {
    const { wear, celebrate, worn } = dresser();

    wear(toLoadout({ head: 'diamond-crown' }));
    expect(worn).toMatchObject({ crown: 'diamond', loadout: { headTop: null } });
    celebrate('hat');
    wear(toLoadout({ head: 'diamond-crown' }));
    expect(worn).toMatchObject({ hat: true, crown: '' });
    vi.advanceTimersByTime(10_000);
    expect(worn).toMatchObject({ hat: false, crown: 'diamond' });
    wear(toLoadout({ head: 'gold-crown' }));
    expect(worn.crown).toBe('gold');
  });

  it('goes back to the outfit after showing an item just earned', () => {
    const { wear, celebrate, worn } = dresser();
    wear(toLoadout({ head: 'beret' }));

    celebrate('hat');
    wear(toLoadout({ head: 'beret' }));
    expect(worn.hat).toBe(true);
    vi.advanceTimersByTime(10_000);

    expect(worn.hat).toBe(false);
    expect(worn.loadout.headTop).toBe('beret');
  });

  it('lets a new choice win over the celebration', () => {
    const { wear, celebrate, worn } = dresser();
    wear(toLoadout({ head: 'beret' }));
    celebrate('hat');

    wear(toLoadout({ head: 'chef-hat' }));

    expect(worn.hat).toBe(false);
    expect(worn.loadout.headTop).toBe('chef-hat');
  });
});
