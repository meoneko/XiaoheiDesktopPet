import type { CatSkinConfig } from '../kurocat/src/catSkins';
import type { AccessoryLoadout } from '../kurocat/src/wardrobeTypes';
import type { HitZone } from './deskHitTest';
import { toDeskCat } from './deskCats';
import { toLoadout } from './deskOutfit';

const PROTOCOL_VERSION = 1;
const DESK_READY_TYPE = 'desk_ready';
const SETTINGS_SYNC_TYPE = 'settings_sync';
const HIT_TEST_TYPE = 'hit_test';
const HIT_TEST_RESULT_TYPE = 'hit_test_result';
const CAT_PETTED_TYPE = 'cat_petted';
const MENU_REQUESTED_TYPE = 'menu_requested';
const ERROR_TYPE = 'bridge_error';
const MALFORMED_REASON = 'malformed';

export interface BridgeMessage {
  version: number;
  type: string;
  payload: object;
}

export function connectHostBridge(
  host: {
    postMessage(message: BridgeMessage): void;
    addEventListener(type: 'message', listener: (event: { data: unknown }) => void): void;
  },
  handlers: {
    onSettings(settings: { cat: CatSkinConfig; loadout: AccessoryLoadout }): void;
    onHitTest(x: number, y: number): HitZone;
  },
): { catPetted(): void; menuRequested(): void } {
  const send = (type: string, payload: object) => host.postMessage({ version: PROTOCOL_VERSION, type, payload });

  const receive = (data: unknown) => {
    const { version, type, payload } = (data ?? {}) as Partial<BridgeMessage>;
    const refuse = (reason: string) => send(ERROR_TYPE, { reason, type: typeof type === 'string' ? type : '' });

    // Never answered, so that two sides cannot answer each other forever.
    if (type === ERROR_TYPE) {
      console.warn('The host refused a message.', payload);
    } else if (typeof type !== 'string') {
      refuse(MALFORMED_REASON);
    } else if (version !== PROTOCOL_VERSION) {
      refuse('unknown_version');
    } else if (type === HIT_TEST_TYPE) {
      const { id, x, y } = (payload ?? {}) as Record<string, unknown>;
      if ((typeof id === 'number') && (typeof x === 'number') && (typeof y === 'number')) {
        send(HIT_TEST_RESULT_TYPE, { id, zone: handlers.onHitTest(x, y) });
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type !== SETTINGS_SYNC_TYPE) {
      refuse('unknown_type');
    } else {
      const { skin, outfit } = (payload ?? {}) as { skin?: unknown; outfit?: unknown };
      const cat = toDeskCat(skin);
      if (cat) {
        handlers.onSettings({ cat, loadout: toLoadout(outfit) });
      } else {
        refuse(MALFORMED_REASON);
      }
    }
  };

  host.addEventListener('message', (event) => receive(event.data));
  send(DESK_READY_TYPE, {});
  return {
    catPetted: () => send(CAT_PETTED_TYPE, {}),
    menuRequested: () => send(MENU_REQUESTED_TYPE, {}),
  };
}
