import { describe, expect, it } from 'vitest';
import { FISH_CATALOG } from '../kurocat/src/fishingDesktop';
import { toSection, toSnapshot } from './fishingState';

// Upstream's weights, the plain one and the one with luck, for the catches one cat can make alone.
const ODDS = [
  ['drumstick', 0.238, 0.155],
  ['puffer', 0.18, 0.15],
  ['salmon', 0.18, 0.17],
  ['turtle', 0.11, 0.12],
  ['koi', 0.1, 0.12],
  ['octopus', 0.07, 0.08],
  ['lobster', 0.05, 0.06],
  ['crab', 0.03, 0.05],
  ['crown', 0.01, 0.02],
  ['diamond_crown', 0.002, 0.005],
  ['arowana', 0.01, 0.02],
  ['manta', 0.008, 0.016],
  ['narwhal', 0.005, 0.012],
  ['angler', 0.005, 0.012],
  ['oarfish', 0.002, 0.01],
];

const saved = {
  spent: 3,
  rule: 'casual',
  play: 'manual',
  lucky: 2,
  treats: { chicken: 0, salmon: 4, lobster: 1 },
  catches: { salmon: 2 },
};

describe('fishing', () => {
  it('rolls the fifteen solo catches at upstream odds and nothing of the co-op ones', () => {
    expect(FISH_CATALOG.map((fish) => [fish.id, fish.chance, fish.luckyChance])).toEqual(ODDS);
  });

  it('starts a new player in focus mode, with the cat fishing and the casts the host counted', () => {
    const snapshot = toSnapshot({}, 5);

    expect(snapshot).toMatchObject({ ruleMode: 'focus', playMode: 'companion', fishingCasts: 5 });
    expect(snapshot.treatBag).toEqual({ chicken: 2, salmon: 2, lobster: 2 });
  });

  it('takes what was spent off what the host says was earned', () => {
    const snapshot = toSnapshot(saved, 9);

    expect(snapshot).toMatchObject({ fishingCasts: 6, ruleMode: 'casual', playMode: 'manual', luckyCastsLeft: 2 });
    expect(toSection(snapshot, 9, false)).toMatchObject({ ...saved, catches: { salmon: 2, crab: 0 } });
  });

  it('gives back the cast that is still on the line', () => {
    const snapshot = toSnapshot({ spent: 0 }, 5);
    snapshot.fishingCasts -= 1;

    expect(toSection(snapshot, 5, true).spent).toBe(0);
    expect(toSection(snapshot, 5, false).spent).toBe(1);
  });

  it('adds twenty casts for every crown caught', () => {
    const snapshot = toSnapshot({ spent: 1, catches: { crown: 1, diamond_crown: 1 } }, 5);

    expect(snapshot).toMatchObject({ fishingCasts: 44, crownUnlocked: true, diamondCrownUnlocked: true });
    expect(toSection(snapshot, 5, false).spent).toBe(1);
  });
});
