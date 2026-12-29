import type { CatSkinConfig } from '../kurocat/src/catSkins';
import { toDeskCat } from './deskCats';

const PROTOCOL_VERSION = 1;
const DESK_READY_TYPE = 'desk_ready';
const SETTINGS_SYNC_TYPE = 'settings_sync';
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
  handlers: { onSettings(settings: { cat: CatSkinConfig }): void },
): void {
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
    } else if (type !== SETTINGS_SYNC_TYPE) {
      refuse('unknown_type');
    } else {
      const cat = toDeskCat((payload as { skin?: unknown } | undefined)?.skin);
      if (cat) {
        handlers.onSettings({ cat });
      } else {
        refuse(MALFORMED_REASON);
      }
    }
  };

  host.addEventListener('message', (event) => receive(event.data));
  send(DESK_READY_TYPE, {});
}
