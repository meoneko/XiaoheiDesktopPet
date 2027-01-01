import { describe, expect, it } from 'vitest';
import type { CatSkinConfig } from '../kurocat/src/catSkins';
import type { AccessoryLoadout } from '../kurocat/src/wardrobeTypes';
import { connectHostBridge, type BridgeMessage } from './hostBridge';

function connect() {
  const sent: BridgeMessage[] = [];
  const applied: CatSkinConfig[] = [];
  const asked: [number, number][] = [];
  const told: unknown[] = [];
  const worn: AccessoryLoadout[] = [];
  const boards: string[] = [];
  const knits: boolean[] = [];
  let listener: (event: { data: unknown }) => void = () => {};
  const bridge = connectHostBridge(
    {
      postMessage: (message) => sent.push(message),
      addEventListener: (_type, added) => {
        listener = added;
      },
    },
    {
      onSettings: ({ cat, loadout, keyboard, knitting }) => {
        knits.push(knitting);
        applied.push(cat);
        worn.push(loadout);
        boards.push(keyboard);
      },
      onHitTest: (x, y) => {
        asked.push([x, y]);
        return 'desk';
      },
      onInput: (event) => told.push(event),
      onInputReset: () => told.push('reset'),
      onPrivacy: (isShielded) => told.push({ isShielded }),
      onGameGuard: (isOn, isCovered) => told.push({ isOn, isCovered }),
      onCompanionPose: (isTyping, mood) => told.push({ isTyping, mood }),
      onProgress: (section, revision, data) => told.push({ section, revision, data }),
      onSaved: (section, revision, data, isSaved) => told.push({ section, revision, data, isSaved }),
      onTyped: () => told.push('typed'),
      onOpenActivity: (activity) => told.push({ activity }),
      onCloseActivity: () => told.push('close'),
      onCasts: (earned) => told.push({ earned }),
      onWandView: () => {},
      onSound: (effects) => told.push({ effects }),
    },
  );
  return { bridge, sent, applied, worn, boards, knits, asked, told, receive: (data: unknown) => listener({ data }) };
}

const colors = { fur: '#f7a44c', innerEar: '#ffe3c4', pupil: '#2d1a0e', blush: '#ff7b7b' };
const settings = (id: string, more: object = {}) => ({
  version: 1,
  type: 'settings_sync',
  payload: { skin: { id, name: 'Mochi Trắng', ...colors, ...more } },
});
const error = (reason: string, type: string) => ({ version: 1, type: 'bridge_error', payload: { reason, type } });

describe('host bridge', () => {
  it('passes on the casts earned and the level of the effects, and refuses impossible ones', () => {
    const page = connect();

    for (const [type, payload] of [
      ['casts_changed', { earned: 7 }],
      ['casts_changed', { earned: -1 }],
      ['sound_changed', { effects: 0.4 }],
      ['sound_changed', { effects: 2 }],
    ] as const) {
      page.receive({ version: 1, type, payload });
    }

    expect(page.told).toEqual([{ earned: 7 }, { effects: 0.4 }]);
    expect(page.sent.slice(1)).toEqual([error('malformed', 'casts_changed'), error('malformed', 'sound_changed')]);
  });

  it('passes on the activity messages, and sends what the page reports about them', () => {
    const page = connect();

    page.receive({ version: 1, type: 'open_activity', payload: { activity: 'fishing' } });
    page.receive({ version: 1, type: 'close_activity', payload: {} });
    page.receive({ version: 1, type: 'open_activity', payload: { activity: 3 } });
    page.bridge.activityChanged('fishing', true);
    page.bridge.requestResize(640, 520);

    expect(page.told).toEqual([{ activity: 'fishing' }, 'close']);
    expect(page.sent.slice(1)).toEqual([
      error('malformed', 'open_activity'),
      { version: 1, type: 'activity_changed', payload: { activity: 'fishing', open: true } },
      { version: 1, type: 'request_resize', payload: { width: 640, height: 520 } },
    ]);
  });

  it('passes on that a key was counted, without saying which', () => {
    const page = connect();

    page.receive({ version: 1, type: 'typed', payload: {} });

    expect(page.told).toEqual(['typed']);
    expect(page.sent).toHaveLength(1);
  });

  it('says it is ready once it listens', () => {
    expect(connect().sent).toEqual([{ version: 1, type: 'desk_ready', payload: {} }]);
  });

  it('knits only when the settings say true', () => {
    const page = connect();
    const message = settings('calico');

    for (const knitting of [true, 'yes', undefined]) {
      page.receive({ ...message, payload: { ...message.payload, knitting } });
    }

    expect(page.knits).toEqual([true, false, false]);
  });

  it('asks for a section of the progress and saves it on its revision', () => {
    const page = connect();

    page.bridge.loadProgress('knitting');
    page.bridge.saveProgress('knitting', 2, { hatSeconds: 3 });

    expect(page.sent.slice(1)).toEqual([
      { version: 1, type: 'load_progress', payload: { section: 'knitting' } },
      { version: 1, type: 'save_progress', payload: { section: 'knitting', revision: 2, data: { hatSeconds: 3 } } },
    ]);
  });

  it('passes on a section and the result of a save, and refuses what it cannot read', () => {
    const page = connect();
    const payload = { section: 'knitting', revision: 4, data: {} };

    page.receive({ version: 1, type: 'progress_section', payload });
    page.receive({ version: 1, type: 'save_result', payload: { ...payload, saved: false } });
    page.receive({ version: 1, type: 'progress_section', payload: { ...payload, data: [] } });
    page.receive({ version: 1, type: 'save_result', payload });

    expect(page.told).toEqual([payload, { ...payload, isSaved: false }]);
    expect(page.sent.slice(1)).toEqual([
      error('malformed', 'progress_section'),
      error('malformed', 'save_result'),
    ]);
  });

  it('answers a hit test with the number of the question', () => {
    const page = connect();

    page.receive({ version: 1, type: 'hit_test', payload: { id: 7, x: 0.25, y: 0.75 } });

    expect(page.asked).toEqual([[0.25, 0.75]]);
    expect(page.sent[1]).toEqual({ version: 1, type: 'hit_test_result', payload: { id: 7, zone: 'desk' } });
  });

  it('dresses the cat in the outfit of the message, and in nothing without one', () => {
    const page = connect();
    const dressed = settings('calico');

    page.receive({ ...dressed, payload: { ...dressed.payload, outfit: { head: 'beret', neck: 3, headset: 'headphones' } } });
    page.receive(settings('calico'));

    expect(page.worn).toEqual([
      { headTop: 'beret', face: null, neck: null, headset: true },
      { headTop: null, face: null, neck: null, headset: false },
    ]);
  });

  it('lays out the keyboard of the message, and the 65% one without one or with one it does not know', () => {
    const page = connect();
    const message = settings('calico');

    for (const keyboard of ['108', 'macbook', '75']) {
      page.receive({ ...message, payload: { ...message.payload, keyboard } });
    }
    page.receive(message);

    expect(page.boards).toEqual(['108', 'macbook', '65', '65']);
  });

  it('tells the host of a petted cat and a right click', () => {
    const page = connect();

    page.bridge.catPetted();
    page.bridge.menuRequested();

    expect(page.sent.slice(1)).toEqual([
      { version: 1, type: 'cat_petted', payload: {} },
      { version: 1, type: 'menu_requested', payload: {} },
    ]);
  });

  it('passes on input, its reset, the shield and Game Guard', () => {
    const page = connect();
    const key = { kind: 'key', key: 0, down: true };

    page.receive({ version: 1, type: 'input_event', payload: key });
    page.receive({ version: 1, type: 'input_reset', payload: {} });
    page.receive({ version: 1, type: 'privacy_changed', payload: { shielded: true } });
    page.receive({ version: 1, type: 'game_guard_changed', payload: { on: true, covered: false } });

    expect(page.told).toEqual([key, 'reset', { isShielded: true }, { isOn: true, isCovered: false }]);
    expect(page.sent).toHaveLength(1);
  });

  it('uses the tuned cat for the two skins that have one', () => {
    const page = connect();

    page.receive(settings('calico'));
    page.receive(settings('xiaohei'));

    expect(page.applied.map((cat) => cat.name)).toEqual(['Tam Thể', 'Tiểu Hắc']);
    expect(page.sent).toHaveLength(1);
  });

  it.each([
    ['plain', {}, { pattern: 'solid', furColor: '#f7a44c' }],
    ['striped', { stripe: '#c96a1b' }, { pattern: 'tabby', stripeColor: '#c96a1b' }],
    ['patched', { patchA: '#ee933c', patchB: '#2a262b' }, { pattern: 'calico', maskColor: '#ee933c', calicoPatchColor: '#2a262b' }],
  ])('builds a %s skin from its colors', (_name, markings, expected) => {
    const page = connect();

    page.receive(settings('mine', markings));

    expect(page.applied[0]).toMatchObject({ id: 'skin-mine', name: 'Mochi', ...expected });
  });

  it.each([
    ['#26232a', '#ffffff'],
    ['#f7a44c', '#2d1a0e'],
  ])('gives fur %s eyes that show on it', (fur, eyes) => {
    const page = connect();

    page.receive(settings('mine', { fur }));

    expect(page.applied[0].eyeColorTop).toBe(eyes);
  });

  it.each([
    ['an unknown type', { version: 1, type: 'fly', payload: {} }, error('unknown_type', 'fly')],
    ['an unknown version', { ...settings('calico'), version: 2 }, error('unknown_version', 'settings_sync')],
    ['a color that is none', settings('mine', { fur: 'url(x)' }), error('malformed', 'settings_sync')],
    ['no payload', { version: 1, type: 'settings_sync' }, error('malformed', 'settings_sync')],
    ['no type', { version: 1, payload: {} }, error('malformed', '')],
    ['not an object', 'hello', error('malformed', '')],
    ['a hit test with no point', { version: 1, type: 'hit_test', payload: { id: 1 } }, error('malformed', 'hit_test')],
    ['a key with no code', { version: 1, type: 'input_event', payload: { kind: 'key' } }, error('malformed', 'input_event')],
    ['nothing', null, error('malformed', '')],
  ])('answers %s with bridge_error and keeps working', (_name, message, answer) => {
    const page = connect();

    page.receive(message);
    page.receive(settings('calico'));

    expect(page.sent.slice(1)).toEqual([answer]);
    expect(page.applied.map((cat) => cat.id)).toEqual(['calico']);
  });

  it.each([1, 2])('never answers a bridge_error of version %i, so two sides cannot loop', (version) => {
    const page = connect();

    page.receive({ ...error('unknown_type', 'desk_ready'), version });

    expect(page.sent).toHaveLength(1);
  });

  it('hands on the companion pose and refuses one it cannot read', () => {
    const page = connect();
    const pose = (payload: object) => page.receive({ version: 1, type: 'companion_pose', payload });

    pose({ typing: true });
    pose({ typing: false, mood: 'love' });
    pose({ typing: 'yes' });
    pose({ typing: true, mood: 'bored' });

    expect(page.told).toEqual([
      { isTyping: true, mood: undefined },
      { isTyping: false, mood: 'love' },
    ]);
    expect(page.sent.filter((message) => message.type === 'bridge_error')).toHaveLength(2);
  });
});
