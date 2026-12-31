import type { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import type { SectionData } from './progressSection';

// The host refuses a time above this; the engine keeps counting after the unlock.
const SECONDS_PER_ITEM = 5400;
const SAVE_GAP_MS = 30_000;

export type KnittedItem = 'hat' | 'scarf';

type KnittingEngine = Pick<KuroCatEngine3D, 'setKnittingState' | 'stopKnitting' | 'onKnittingChange'>;

const toSeconds = (value: unknown) =>
  typeof value === 'number' && value > 0 ? Math.min(value, SECONDS_PER_ITEM) : 0;

export function createKnitting(
  engine: KnittingEngine,
  save: (data: SectionData) => void,
  onUnlocked: (item: KnittedItem) => void,
) {
  let stored = { hatSeconds: 0, scarfSeconds: 0 };
  let savedAt = -SAVE_GAP_MS;

  engine.onKnittingChange = (snapshot, reason) => {
    // 'hat' and 'scarf' tell of what is worn, not of time knitted.
    if ((reason === 'hat') || (reason === 'scarf')) {
      return;
    }
    if (reason === 'unlocked') {
      onUnlocked(snapshot.christmasScarfUnlocked ? 'scarf' : 'hat');
    }
    const next = { hatSeconds: toSeconds(snapshot.totalSeconds), scarfSeconds: toSeconds(snapshot.scarfSeconds) };
    const isDue = (reason === 'stop') || (reason === 'unlocked') || (performance.now() - savedAt >= SAVE_GAP_MS);
    if (isDue && ((next.hatSeconds !== stored.hatSeconds) || (next.scarfSeconds !== stored.scarfSeconds))) {
      stored = next;
      savedAt = performance.now();
      save(next);
    }
  };

  return {
    adopt(data: SectionData) {
      stored = { hatSeconds: toSeconds(data.hatSeconds), scarfSeconds: toSeconds(data.scarfSeconds) };
      // The engine normalizes instead of merging, so what was cleared has to be said.
      engine.setKnittingState({
        totalSeconds: stored.hatSeconds,
        santaHatUnlocked: stored.hatSeconds >= SECONDS_PER_ITEM,
        scarfSeconds: stored.scarfSeconds,
        christmasScarfUnlocked: stored.scarfSeconds >= SECONDS_PER_ITEM,
      });
      // It may be knitting an item that is not next anymore. After the state, so that 'stop' saves nothing old.
      engine.stopKnitting();
    },
  };
}
