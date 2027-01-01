import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PIANO_KEYS } from '../../kurocat/src/piano/pianoAudio';
import { createDeskInput } from '../deskInput';
import { fakeDocument, FakeElement } from './fakeDom';
import { open, type PianoDesk } from './piano';

const calls: string[] = [];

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
    catAutoPlaying = false;
    synth = { allNotesOff() {}, setVolume() {}, setMuted() {}, preload: async () => {}, unlock() {} };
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
    desk = { engine: { privacyMode: false }, canvas: {}, sound: () => 1, exit() {} } as unknown as PianoDesk;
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

  it('plays nothing of what the host tells the page was typed', () => {
    opened();
    const cat = { onKeyDown() {}, onKeyUp() {}, onMouseDown() {}, onMouseUp() {}, onMouseWheel() {},
      onGlobalMouseMove() {} };

    createDeskInput(cat).apply({ kind: 'key', key: 0x41, down: true });

    expect(calls).toEqual([]);
  });
});
