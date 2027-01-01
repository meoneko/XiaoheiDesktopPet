import type { CatSkinConfig } from '../kurocat/src/catSkins';
import { isKeyboardLayoutId, type KeyboardLayoutId } from '../kurocat/src/keyboardLayout';
import type { AccessoryLoadout } from '../kurocat/src/wardrobeTypes';
import type { HitZone } from './deskHitTest';
import { toDeskCat } from './deskCats';
import type { DeskInputEvent } from './deskInput';
import { toLoadout } from './deskOutfit';
import type { SectionData } from './progressSection';

const PROTOCOL_VERSION = 1;
const DESK_READY_TYPE = 'desk_ready';
const SETTINGS_SYNC_TYPE = 'settings_sync';
const HIT_TEST_TYPE = 'hit_test';
const HIT_TEST_RESULT_TYPE = 'hit_test_result';
const CAT_PETTED_TYPE = 'cat_petted';
const MENU_REQUESTED_TYPE = 'menu_requested';
const INPUT_EVENT_TYPE = 'input_event';
const INPUT_RESET_TYPE = 'input_reset';
const PRIVACY_CHANGED_TYPE = 'privacy_changed';
const GAME_GUARD_CHANGED_TYPE = 'game_guard_changed';
const COMPANION_POSE_TYPE = 'companion_pose';
const LOAD_PROGRESS_TYPE = 'load_progress';
const SAVE_PROGRESS_TYPE = 'save_progress';
const PROGRESS_SECTION_TYPE = 'progress_section';
const SAVE_RESULT_TYPE = 'save_result';
const OPEN_ACTIVITY_TYPE = 'open_activity';
const CLOSE_ACTIVITY_TYPE = 'close_activity';
const ACTIVITY_CHANGED_TYPE = 'activity_changed';
const REQUEST_RESIZE_TYPE = 'request_resize';
const MOODS = ['happy', 'love', 'celebrate', 'sad', 'angry', 'surprised', 'sleepy'] as const;
const CASTS_CHANGED_TYPE = 'casts_changed';
const SOUND_CHANGED_TYPE = 'sound_changed';
const TYPED_TYPE = 'typed';
const WAND_VIEW_TYPE = 'wand_view';
const REQUEST_PLACE_TYPE = 'request_place';
const REQUEST_KEYBOARD_TYPE = 'request_keyboard';
const ERROR_TYPE = 'bridge_error';
const MALFORMED_REASON = 'malformed';

export type Mood = (typeof MOODS)[number];

export interface BridgeMessage {
  version: number;
  type: string;
  payload: object;
}

function toInputEvent(payload: unknown): DeskInputEvent | undefined {
  const { kind, key, button, down, delta, x, y } = (payload ?? {}) as Record<string, unknown>;
  const isValid =
    (kind === 'key' && typeof key === 'number' && typeof down === 'boolean') ||
    (kind === 'button' && typeof button === 'string' && typeof down === 'boolean') ||
    (kind === 'wheel' && typeof delta === 'number') ||
    (kind === 'pointer' && typeof x === 'number' && typeof y === 'number');
  return isValid ? (payload as DeskInputEvent) : undefined;
}

function toSection(payload: unknown): { section: string; revision: number; data: SectionData } | undefined {
  const { section, revision, data } = (payload ?? {}) as Record<string, unknown>;
  const isValid = typeof section === 'string' && typeof revision === 'number'
    && typeof data === 'object' && data !== null && !Array.isArray(data);
  return isValid ? { section, revision, data: data as SectionData } : undefined;
}

// The screen of a game of the teaser wand, in pixels at 100% scale from the corner of its work area: the size of
// the work area, the window of the cat, and the pointer unless it is away or the scene stands still.
export interface WandView {
  areaWidth: number;
  areaHeight: number;
  left: number;
  top: number;
  width: number;
  height: number;
  pointer: { x: number; y: number } | null;
}

function toWandView(payload: unknown): WandView | undefined {
  const view = (payload ?? {}) as WandView;
  const isNumber = (value: unknown) => Number.isFinite(value);
  const isValid = [view.areaWidth, view.areaHeight, view.left, view.top, view.width, view.height].every(isNumber)
    && ((view.pointer === null) || (isNumber(view.pointer?.x) && isNumber(view.pointer?.y)));
  return isValid ? view : undefined;
}

export function connectHostBridge(
  host: {
    postMessage(message: BridgeMessage): void;
    addEventListener(type: 'message', listener: (event: { data: unknown }) => void): void;
  },
  handlers: {
    onSettings(settings: {
      cat: CatSkinConfig;
      loadout: AccessoryLoadout;
      keyboard: KeyboardLayoutId;
      knitting: boolean;
    }): void;
    onProgress(section: string, revision: number, data: SectionData): void;
    onSaved(section: string, revision: number, data: SectionData, isSaved: boolean): void;
    onHitTest(x: number, y: number): HitZone;
    onInput(event: DeskInputEvent): void;
    onInputReset(): void;
    onPrivacy(isShielded: boolean): void;
    onGameGuard(isOn: boolean, isCovered: boolean): void;
    onCompanionPose(isTyping: boolean, mood?: Mood): void;
    onOpenActivity(activity: string): void;
    onCloseActivity(): void;
    onCasts(earned: number): void;
    onSound(effects: number): void;
    onTyped(): void;
    onWandView(view: WandView): void;
  },
): {
  catPetted(): void;
  menuRequested(): void;
  loadProgress(section: string): void;
  saveProgress(section: string, revision: number, data: SectionData): void;
  activityChanged(activity: string, open: boolean): void;
  requestResize(width: number, height: number): void;
  requestPlace(x: number, y: number): void;
  requestKeyboard(held: boolean): void;
} {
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
    } else if (type === INPUT_EVENT_TYPE) {
      const event = toInputEvent(payload);
      if (event) {
        handlers.onInput(event);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === WAND_VIEW_TYPE) {
      const view = toWandView(payload);
      if (view) {
        handlers.onWandView(view);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === TYPED_TYPE) {
      handlers.onTyped();
    } else if (type === INPUT_RESET_TYPE) {
      handlers.onInputReset();
    } else if (type === PRIVACY_CHANGED_TYPE) {
      const { shielded } = (payload ?? {}) as Record<string, unknown>;
      if (typeof shielded === 'boolean') {
        handlers.onPrivacy(shielded);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === GAME_GUARD_CHANGED_TYPE) {
      const { on, covered } = (payload ?? {}) as Record<string, unknown>;
      if (typeof on === 'boolean' && typeof covered === 'boolean') {
        handlers.onGameGuard(on, covered);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === COMPANION_POSE_TYPE) {
      const { typing, mood } = (payload ?? {}) as Record<string, unknown>;
      if (typeof typing === 'boolean' && (mood === undefined || MOODS.includes(mood as Mood))) {
        handlers.onCompanionPose(typing, mood as Mood | undefined);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === OPEN_ACTIVITY_TYPE) {
      const { activity } = (payload ?? {}) as Record<string, unknown>;
      if (typeof activity === 'string') {
        handlers.onOpenActivity(activity);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === CLOSE_ACTIVITY_TYPE) {
      handlers.onCloseActivity();
    } else if (type === CASTS_CHANGED_TYPE) {
      const { earned } = (payload ?? {}) as Record<string, unknown>;
      if (typeof earned === 'number' && Number.isInteger(earned) && earned >= 0) {
        handlers.onCasts(earned);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === SOUND_CHANGED_TYPE) {
      const { effects } = (payload ?? {}) as Record<string, unknown>;
      if (typeof effects === 'number' && effects >= 0 && effects <= 1) {
        handlers.onSound(effects);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === PROGRESS_SECTION_TYPE) {
      const progress = toSection(payload);
      if (progress) {
        handlers.onProgress(progress.section, progress.revision, progress.data);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type === SAVE_RESULT_TYPE) {
      const progress = toSection(payload);
      const { saved } = (payload ?? {}) as Record<string, unknown>;
      if (progress && typeof saved === 'boolean') {
        handlers.onSaved(progress.section, progress.revision, progress.data, saved);
      } else {
        refuse(MALFORMED_REASON);
      }
    } else if (type !== SETTINGS_SYNC_TYPE) {
      refuse('unknown_type');
    } else {
      const { skin, outfit, keyboard, knitting } = (payload ?? {}) as Record<string, unknown>;
      const cat = toDeskCat(skin);
      if (cat) {
        const layout = isKeyboardLayoutId(keyboard) ? keyboard : '65';
        handlers.onSettings({ cat, loadout: toLoadout(outfit), keyboard: layout, knitting: knitting === true });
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
    loadProgress: (section) => send(LOAD_PROGRESS_TYPE, { section }),
    saveProgress: (section, revision, data) => send(SAVE_PROGRESS_TYPE, { section, revision, data }),
    activityChanged: (activity, open) => send(ACTIVITY_CHANGED_TYPE, { activity, open }),
    requestResize: (width, height) => send(REQUEST_RESIZE_TYPE, { width, height }),
    requestPlace: (x, y) => send(REQUEST_PLACE_TYPE, { x, y }),
    requestKeyboard: (held) => send(REQUEST_KEYBOARD_TYPE, { held }),
  };
}
