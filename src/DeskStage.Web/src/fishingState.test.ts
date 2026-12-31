import { describe, expect, it } from 'vitest';
import { FISH_CATALOG } from '../kurocat/src/fishingDesktop';
import { duplicateCount, tankSpecies, toSection, toSnapshot, tradeDuplicates } from './fishingState';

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

describe('aquarium', () => {
  const caught = { ...saved, traded: {}, catches: { drumstick: 4, salmon: 3, oarfish: 1, crown: 3 } };

  it('holds one fish for each tank species caught, and no drumstick or crown', () => {
    expect(tankSpecies(caught)).toEqual(['oarfish', 'salmon']);
    expect(tankSpecies({})).toEqual([]);
  });

  it('turns duplicates into the treats of their species, once', () => {
    const data = { ...saved, catches: { salmon: 3, oarfish: 2, koi: 1 } };

    const traded = tradeDuplicates(data, 9);

    // Two salmon give a salmon treat each, one oarfish gives five lobster treats.
    expect(traded.treats).toEqual({ chicken: 0, salmon: 6, lobster: 6 });
    expect(traded.traded).toEqual({ salmon: 2, oarfish: 1 });
    expect(duplicateCount(traded)).toBe(0);
    expect(tradeDuplicates(traded, 9)).toEqual(traded);
    expect(tankSpecies(traded)).toEqual(tankSpecies(data));
  });

  it('keeps the catches, the crowns and their casts when duplicates are traded', () => {
    const before = toSnapshot(caught, 9);

    const after = toSnapshot(tradeDuplicates(caught, 9), 9);

    expect(after.dexCounts).toEqual(before.dexCounts);
    expect(after).toMatchObject({ crownUnlocked: true, fishingCasts: before.fishingCasts });
  });

  it('counts a fish caught after a trade as one more duplicate', () => {
    const traded = tradeDuplicates({ ...saved, catches: { salmon: 3 } }, 9);

    expect(duplicateCount({ ...traded, catches: { salmon: 4 } })).toBe(1);
  });
});
