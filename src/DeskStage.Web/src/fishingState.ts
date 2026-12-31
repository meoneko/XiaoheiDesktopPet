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
  listener?: {
    progress(data: SectionData): void;
    casts(earned: number): void;
    sound(): void;
    outfit(): void;
  };
}

const toCount = (value: unknown) =>
  typeof value === 'number' && Number.isFinite(value) && value > 0 ? Math.floor(value) : 0;

const bonusCasts = (catches: Record<string, number>) =>
  CROWN_BONUS_CASTS * ((catches.crown ?? 0) + (catches.diamond_crown ?? 0));

// The host counts the casts earned and the page those spent; a crown's bonus follows from the catches.
export function toSnapshot(data: SectionData, earned: number): FishingSnapshot {
  const snapshot = cloneFishingSnapshot(DEFAULT_FISHING_SNAPSHOT);
  const catches = (data.catches ?? {}) as Record<string, unknown>;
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
export function toSection(snapshot: FishingSnapshot, earned: number, isOnLine: boolean): SectionData {
  const total = earned + bonusCasts(snapshot.dexCounts);
  return {
    spent: Math.max(0, total - snapshot.fishingCasts - (isOnLine ? 1 : 0)),
    rule: snapshot.ruleMode,
    play: snapshot.playMode,
    lucky: snapshot.luckyCastsLeft,
    treats: { ...snapshot.treatBag },
    catches: Object.fromEntries(SOLO_FISHING_CATCH_IDS.map((id) => [id, snapshot.dexCounts[id]])),
  };
}
