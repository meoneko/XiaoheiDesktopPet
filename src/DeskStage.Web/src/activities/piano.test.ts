import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PIANO_KEYS } from '../../kurocat/src/piano/pianoAudio';
import { createDeskInput } from '../deskInput';
import { fakeDocument, FakeElement } from './fakeDom';
import { open, type PianoDesk } from './piano';
import { toState } from '../pianoState';

const calls: string[] = [];
let perf: { mode: string; muted: boolean; onPieceEnded: null | (() => boolean) };

vi.mock('../../kurocat/src/piano/pianoStage3d', () => ({
  PianoStage3D: class {
    start() {}
    stop() {}
    dispose() {}
    setPrivacyMode() {}
  },
}));

vi.mock('../../kurocat/src/piano/pianoAudio', async (original) => ({
  ...(await original<typeof import('../../kurocat/src/piano/pianoAudio')>()),
  ClassicalPianoPerformance: class {
    mode = 'free';
    muted = false;
    onPieceEnded = null;
    catAutoPlaying = false;
    synth = {
      allNotesOff() {},
      setVolume() {},
      setMuted: (isMuted: boolean) => {
        this.muted = isMuted;
      },
      preload: async () => {},
      unlock() {},
    };
    constructor() {
      perf = this;
    }
    setMode(mode: string) {
      this.mode = mode;
    }
    onComputerKeyDown(code: string) {
      calls.push(`down ${code}`);
      return true;
    }
    onComputerKeyUp(code: string) {
      calls.push(`up ${code}`);
    }
    loadPiece = async () => {};
    restartPiece() {}
    toggleAutoPlay() {}
    dispose() {}
  },
}));

describe('piano', () => {
  let listeners: Record<string, (event?: object) => void>;
  let desk: PianoDesk;
  let saved: object[];
  let keyboard: boolean[];
  const click = (root: FakeElement, text: string) => root.find(text)!.click();
  const send = (type: string, code = 'KeyA', more: object = {}) =>
    listeners[type]?.({ code, key: 'a', isTrusted: true, preventDefault() {}, ...more });
  const opened = () => open(new FakeElement() as unknown as HTMLElement, desk);

  beforeEach(() => {
    calls.length = 0;
    listeners = {};
    vi.stubGlobal('document', { ...fakeDocument, hasFocus: () => true });
    vi.stubGlobal('addEventListener', (type: string, listener: (event?: object) => void) => {
      listeners[type] = listener;
    });
    vi.stubGlobal('removeEventListener', (type: string) => {
      delete listeners[type];
    });
    saved = [];
    keyboard = [];
    desk = {
      engine: { privacyMode: false },
      canvas: {},
      load() {},
      save: (data: object) => saved.push(data),
      sound: () => 1,
      keyboard: (isHeld: boolean) => keyboard.push(isHeld),
      exit() {},
    } as unknown as PianoDesk;
  });
  afterEach(() => vi.unstubAllGlobals());

  it('has thirty keys from C3 to F5, each on a physical key of its own', () => {
    expect([PIANO_KEYS.length, PIANO_KEYS[0].noteName, PIANO_KEYS.at(-1)!.noteName]).toEqual([30, 'C3', 'F5']);
    expect(new Set(PIANO_KEYS.map((key) => key.keyCode).filter(Boolean)).size).toBe(30);
  });

  it('plays a trusted press once, whatever letter an input method makes of it', () => {
    opened();

    send('keydown', 'KeyA', { key: 'Process' });
    send('keydown', 'KeyA', { repeat: true });
    send('keydown', 'KeyS', { isTrusted: false });
    send('keydown', 'KeyD', { ctrlKey: true });
    send('keyup');

    expect(calls).toEqual(['down KeyA', 'up KeyA']);
  });

  it.each(['blur', 'pause', 'shield', 'close'])('releases a held key on %s', (ending) => {
    const piano = opened();
    send('keydown');

    if (ending === 'blur') {
      send('blur');
    } else if (ending === 'shield') {
      (desk.engine as { privacyMode: boolean }).privacyMode = true;
      desk.listener!.privacy();
    } else {
      piano[ending as 'pause' | 'close']();
    }

    expect(calls).toEqual(['down KeyA', 'up KeyA']);
  });

  it('takes the saved way of playing and asks for the keyboard in free play alone', () => {
    const root = new FakeElement();
    open(root as unknown as HTMLElement, desk);

    desk.listener!.progress({ mode: 'listen', piece: 'canon-d', plays: {} });
    click(root, 'Tự chơi');
    click(root, 'Gõ thành nhạc');
    click(root, 'Tự chơi');

    expect(keyboard).toEqual([false, true, false, true]);
    expect(saved.at(-1)).toEqual({ mode: 'free', piece: 'canon-d', plays: {} });
    expect(toState({})).toEqual({ mode: 'free', piece: 'fur-elise', plays: {} });
  });

  it('plays one step for a typed key in typing into music and nothing in the other two ways', () => {
    opened();
    for (const mode of ['free', 'listen', 'type']) {
      calls.length = 0;
      desk.listener!.progress({});
      perf.mode = mode === 'type' ? 'seamless' : mode;

      desk.listener!.typed();

      expect(calls).toEqual(mode === 'type' ? ['down Typed'] : []);
    }
  });

  it('is muted while stopped, so that a click on a key is silent', () => {
    const piano = opened();

    piano.pause();
    expect(perf.muted).toBe(true);
    piano.resume();
    expect(perf.muted).toBe(false);
  });

  it('counts a piece played to its end and goes on to another', () => {
    opened();
    desk.listener!.progress({ mode: 'listen', piece: 'canon-d', plays: { 'canon-d': 1 } });

    expect(perf.onPieceEnded!()).toBe(true);

    const last = saved.at(-1) as { piece: string; plays: Record<string, number> };
    expect(last.plays['canon-d']).toBe(2);
    expect(last.piece).not.toBe('canon-d');
  });

  it('plays nothing of what the input events of the host say was typed', () => {
    opened();
    const cat = { onKeyDown() {}, onKeyUp() {}, onMouseDown() {}, onMouseUp() {}, onMouseWheel() {},
      onGlobalMouseMove() {} };

    createDeskInput(cat).apply({ kind: 'key', key: 0x41, down: true });

    expect(calls).toEqual([]);
  });
});
