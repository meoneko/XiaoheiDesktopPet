import type { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import type { AccessoryStage3D } from '../kurocat/src/wardrobeAccessories';
import type { AccessoryLoadout } from '../kurocat/src/wardrobeTypes';
import type { KnittedItem } from './deskKnitting';

const toItem = (value: unknown) => (typeof value === 'string' ? value : null);

export function toLoadout(outfit: unknown): AccessoryLoadout {
  const { head, face, neck, headset } = (outfit ?? {}) as Record<string, unknown>;
  return { headTop: toItem(head), face: toItem(face), neck: toItem(neck), headset: headset === 'headphones' };
}

// The engine draws these and the crowns itself, not the wardrobe.
const HAT = 'santa-hat';
const SCARF = 'christmas-scarf';
const CROWNS: Record<string, 'gold' | 'diamond'> = { 'gold-crown': 'gold', 'diamond-crown': 'diamond' };
const CELEBRATION_MS = 10_000;

export function createDresser(
  engine: Pick<KuroCatEngine3D, 'setSantaHatVisible' | 'setChristmasScarfVisible' | 'setCollar' | 'setCrownVisible'>,
  wardrobe: Pick<AccessoryStage3D, 'apply'>,
) {
  let loadout = toLoadout(undefined);
  // An item just earned, which the engine put on by itself and keeps on for a moment.
  let earned: KnittedItem | undefined;
  let celebration: ReturnType<typeof setTimeout> | undefined;

  const dress = () => {
    const hasHat = (earned === 'hat') || (loadout.headTop === HAT);
    const hasScarf = (earned === 'scarf') || (loadout.neck === SCARF);
    // Showing one also marks it unlocked in the engine, so only the host's outfit or an unlock may ask.
    engine.setSantaHatVisible(hasHat, false);
    engine.setChristmasScarfVisible(hasScarf, false);
    const crown = hasHat ? undefined : CROWNS[loadout.headTop ?? ''];
    engine.setCrownVisible(crown !== undefined, crown);
    wardrobe.apply({
      ...loadout,
      headTop: hasHat || crown ? null : loadout.headTop,
      neck: hasScarf ? null : loadout.neck,
    });
    // The wardrobe takes the collar off; the bell stays unless something else is worn at the neck.
    engine.setCollar(hasScarf || loadout.neck ? 'none' : 'red');
  };

  const endCelebration = () => {
    clearTimeout(celebration);
    earned = undefined;
  };

  return {
    wear(next: AccessoryLoadout) {
      // A new choice wins over the celebration; the same settings sent again do not end it.
      if (JSON.stringify(next) !== JSON.stringify(loadout)) {
        endCelebration();
      }
      loadout = next;
      dress();
    },
    celebrate(item: KnittedItem) {
      endCelebration();
      earned = item;
      celebration = setTimeout(() => {
        endCelebration();
        dress();
      }, CELEBRATION_MS);
    },
  };
}
