import { findDeskCat } from './deskCats';

const PROTOCOL_VERSION = 1;
const ERROR_TYPE = 'bridge_error';

export interface BridgeMessage {
  version: number;
  type: string;
  payload: object;
}

export interface DeskSettings {
  cat: string;
}

export interface BridgeHost {
  postMessage(message: BridgeMessage): void;
  addEventListener(type: 'message', listener: (event: { data: unknown }) => void): void;
}

export interface BridgeHandlers {
  onSettings(settings: DeskSettings): void;
}

export function connectHostBridge(host: BridgeHost, handlers: BridgeHandlers): void {
  const send = (type: string, payload: object) => host.postMessage({ version: PROTOCOL_VERSION, type, payload });

  const receive = (data: unknown) => {
    const { version, type, payload } = (data ?? {}) as Partial<BridgeMessage>;
    const refuse = (reason: string) => send(ERROR_TYPE, { reason, type: typeof type === 'string' ? type : '' });

    // Never answered, so that two sides cannot answer each other forever.
    if (type === ERROR_TYPE) {
      console.warn('The host refused a message.', payload);
    } else if (typeof type !== 'string') {
      refuse('malformed');
    } else if (version !== PROTOCOL_VERSION) {
      refuse('unknown_version');
    } else if (type !== 'settings_sync') {
      refuse('unknown_type');
    } else {
      const cat = (payload as Partial<DeskSettings> | undefined)?.cat;
      if (findDeskCat(cat)) {
        handlers.onSettings({ cat: cat! });
      } else {
        refuse('malformed');
      }
    }
  };

  host.addEventListener('message', (event) => receive(event.data));
  send('desk_ready', {});
}
