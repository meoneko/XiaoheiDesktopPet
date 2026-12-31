import { TANK_SPECIES } from '../kurocat/src/aquariumTypes';
import type { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import {
  CROWN_BONUS_CASTS,
  DEFAULT_FISHING_SNAPSHOT,
  SOLO_FISHING_CATCH_IDS,
  cloneFishingSnapshot,
  type FishingSnapshot,
} from '../kurocat/src/fishingTypes';
import type { SectionData } from './progressSection';

// What the page hands the fishing activity, and what the activity wants to hear about.
export interface FishingDesk {
  engine: KuroCatEngine3D;
  load(): void;
  save(data: SectionData): void;
  // The effects channel, 0 when muted or not yet told.
  sound(): number;
  headItem(): string | null;
  exit(): void;
  // While held, the desk and the cat are neither drawn nor shown.
  holdEngine(isHeld: boolean): void;
  listener?: {
    progress(data: SectionData): void;
    casts(earned: number): void;
    sound(): void;
    outfit(): void;
  };
}

const toCount = (value: unknown) =>
  typeof value === 'number' && Number.isFinite(value) && value > 0 ? Math.floor(value) : 0;

const catchCounts = (data: SectionData) => (data.catches ?? {}) as Record<string, unknown>;

// How many duplicates of each tank species became treats. The catches themselves never go down: crowns and
// their casts are derived from them.
function tradedCounts(traded: unknown, catches: Record<string, unknown>) {
  const counts: Record<string, number> = {};
  for (const id of Object.keys(TANK_SPECIES)) {
    const count = Math.min(toCount((traded as Record<string, unknown> | undefined)?.[id]), toCount(catches[id]) - 1);
    if (count > 0) {
      counts[id] = count;
    }
  }
  return counts;
}

// The tank is what was caught: one fish for each species.
export const tankSpecies = (data: SectionData) =>
  Object.keys(TANK_SPECIES).filter((id) => toCount(catchCounts(data)[id]) > 0);

export function duplicateCount(data: SectionData) {
  const catches = catchCounts(data);
  const traded = tradedCounts(data.traded, catches);
  return tankSpecies(data).reduce((sum, id) => sum + toCount(catches[id]) - 1 - (traded[id] ?? 0), 0);
}

// Every duplicate becomes treats, the fish and the treats in one section, so that they are saved in one step.
export function tradeDuplicates(data: SectionData, earned: number): SectionData {
  const snapshot = toSnapshot(data, earned);
  const traded = tradedCounts(data.traded, snapshot.dexCounts);
  for (const id of tankSpecies(data)) {
    const { treatFlavor, treatYield } = TANK_SPECIES[id];
    const caught = toCount(catchCounts(data)[id]);
    snapshot.treatBag[treatFlavor] += (caught - 1 - (traded[id] ?? 0)) * treatYield;
    traded[id] = caught - 1;
  }
  return toSection(snapshot, earned, false, traded);
}

const bonusCasts = (catches: Record<string, number>) =>
  CROWN_BONUS_CASTS * ((catches.crown ?? 0) + (catches.diamond_crown ?? 0));

// The host counts the casts earned and the page those spent; a crown's bonus follows from the catches.
export function toSnapshot(data: SectionData, earned: number): FishingSnapshot {
  const snapshot = cloneFishingSnapshot(DEFAULT_FISHING_SNAPSHOT);
  const catches = catchCounts(data);
  for (const id of SOLO_FISHING_CATCH_IDS) {
    snapshot.dexCounts[id] = toCount(catches[id]);
  }
  const treats = data.treats as Record<string, unknown> | undefined;
  if (treats) {
    snapshot.treatBag = {
      chicken: toCount(treats.chicken),
      salmon: toCount(treats.salmon),
      lobster: toCount(treats.lobster),
    };
  }
  snapshot.ruleMode = data.rule === 'casual' ? 'casual' : 'focus';
  snapshot.typingCountEnabled = snapshot.ruleMode === 'focus';
  snapshot.playMode = data.play === 'manual' ? 'manual' : 'companion';
  snapshot.luckyCastsLeft = toCount(data.lucky);
  snapshot.fishingCasts = Math.max(0, earned + bonusCasts(snapshot.dexCounts) - toCount(data.spent));
  snapshot.caughtCount = Object.values(snapshot.dexCounts).reduce((sum, count) => sum + count, 0);
  return cloneFishingSnapshot(snapshot);
}

// A cast still on the line is not spent yet, so that leaving or restarting gives it back.
export function toSection(
  snapshot: FishingSnapshot,
  earned: number,
  isOnLine: boolean,
  traded?: unknown,
): SectionData {
  const total = earned + bonusCasts(snapshot.dexCounts);
  return {
    spent: Math.max(0, total - snapshot.fishingCasts - (isOnLine ? 1 : 0)),
    rule: snapshot.ruleMode,
    play: snapshot.playMode,
    lucky: snapshot.luckyCastsLeft,
    treats: { ...snapshot.treatBag },
    catches: Object.fromEntries(SOLO_FISHING_CATCH_IDS.map((id) => [id, snapshot.dexCounts[id]])),
    traded: tradedCounts(traded, snapshot.dexCounts),
  };
}
