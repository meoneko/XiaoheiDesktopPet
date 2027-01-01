import './piano.css';
import { ClassicalPianoPerformance, PIANO_KEY_BY_CODE } from '../../kurocat/src/piano/pianoAudio';
import { BUILTIN_PIECE_META, type BuiltinPieceMetaId } from '../../kurocat/src/piano/pianoPieceMeta';
import { PianoStage3D } from '../../kurocat/src/piano/pianoStage3d';
import type { Activity, ActivityModule } from '../deskActivities';
import { PIECE_IDS, toState, type PianoDesk, type PianoSave, type PianoWay } from '../pianoState';
import { add, addButton } from './dom';

export const size: ActivityModule['size'] = { width: 640, height: 520 };

// Upstream's level at full effects.
const FULL_VOLUME = 0.84;

// Upstream's name for each way.
const PERF_MODES = { type: 'seamless', free: 'free', listen: 'listen' } as const;
const WAY_NAMES: [PianoWay, string][] = [['type', 'Gõ thành nhạc'], ['free', 'Tự chơi'], ['listen', 'Mèo đàn']];
const KEY_HINT = "Phím trắng: A–' và Z–M. Phím đen: W–P và 2–7. Hụt nốt thì tắt gõ tiếng Việt.";
// A constant code: the host says that a key was counted, never which.
const TYPED = 'Typed';

const nameOf = (id: BuiltinPieceMetaId) => `${BUILTIN_PIECE_META[id].title} · ${BUILTIN_PIECE_META[id].composer}`;

export type { PianoDesk } from '../pianoState';

export function open(container: HTMLElement, desk: PianoDesk): Activity {
  const { engine } = desk;
  const perf = new ClassicalPianoPerformance();
  const stage = new PianoStage3D(engine, desk.canvas, perf);
  const root = add(container, 'div', 'piano');
  const dock = add(root, 'div', 'piano-dock');
  const list = add(dock, 'div', 'piano-list hidden');
  const hint = add(dock, 'div', 'piano-hint', KEY_HINT);
  const top = add(dock, 'div', 'piano-bar');
  const bar = add(dock, 'div', 'piano-bar');
  const status = add(top, 'span', 'piano-status');
  let state: PianoSave = toState({});
  // The saved choice is taken once; a later copy of the section says only that the counts changed.
  let isLoaded = false;
  // The keys held down, so that their releases are passed on and nothing else is.
  const held = new Set<string>();
  let isPaused = false;
  let wasPlaying = false;
  const save = () => desk.save({ ...state });

  const isQuiet = () => isPaused || engine.privacyMode;
  const show = () => {
    const isFree = perf.mode === 'free';
    const isListening = document.hasFocus();
    if (isFree) {
      status.textContent = isListening ? 'Đang nghe bàn phím' : 'Không nghe bàn phím, bấm vào đàn';
    } else {
      status.textContent = perf.mode === 'listen' ? 'Mèo đang đàn' : 'Gõ ở đâu cũng ra nhạc';
    }
    status.classList.toggle('listening', isFree && isListening);
    status.classList.toggle('deaf', isFree && !isListening);
    hint.classList.toggle('hidden', !isFree);
    piece.textContent = nameOf(state.piece);
    for (const [way, button] of ways) {
      button.ariaPressed = String(way === state.mode);
    }
  };
  // Muted while stopped, so that a click on a key makes no sound either.
  const applySound = () => {
    const gain = desk.sound();
    perf.synth.setVolume(FULL_VOLUME * gain);
    perf.synth.setMuted(gain === 0 || isQuiet());
  };
  const releaseAll = () => {
    held.forEach((code) => perf.onComputerKeyUp(code));
    held.clear();
    // The cat's own playing goes on without the keyboard; what the user struck does not ring on.
    if (perf.mode === 'free') {
      perf.synth.allNotesOff();
    }
  };
  const apply = (way: PianoWay) => {
    releaseAll();
    state.mode = way;
    wasPlaying = false;
    if (way !== 'free') {
      perf.synth.unlock();
    }
    perf.setMode(PERF_MODES[way]);
    hush();
    show();
  };
  const choose = (way: PianoWay) => {
    if (way !== state.mode) {
      apply(way);
      desk.keyboard(way === 'free');
      save();
    }
  };
  const play = (id: BuiltinPieceMetaId) => {
    state.piece = id;
    void perf.loadPiece(id);
    save();
    show();
  };
  // A fullscreen app and the Privacy Shield stop the music; it goes on from where it was.
  const hush = () => {
    if (isQuiet()) {
      releaseAll();
      if (perf.mode !== 'free' && perf.catAutoPlaying) {
        wasPlaying = true;
        perf.toggleAutoPlay();
      }
      perf.synth.allNotesOff();
    } else if (wasPlaying) {
      wasPlaying = false;
      if (perf.mode !== 'free') {
        perf.toggleAutoPlay();
      }
    }
    stage.setPrivacyMode(engine.privacyMode);
    applySound();
  };

  const piece = addButton(top, '', () => list.classList.toggle('hidden'));
  piece.className = 'piano-piece';
  for (const id of PIECE_IDS) {
    addButton(list, nameOf(id), () => {
      list.classList.add('hidden');
      play(id);
    });
  }
  const ways = WAY_NAMES.map(([way, name]) => [way, addButton(bar, name, () => choose(way))] as const);
  addButton(bar, 'Đóng', () => desk.exit());
  // As upstream in its usual order: after its end another piece, picked at random. Free play has no end.
  perf.onPieceEnded = () => {
    if (perf.mode === 'free') {
      return false;
    }
    state.plays[state.piece] = (state.plays[state.piece] ?? 0) + 1;
    const others = PIECE_IDS.filter((id) => id !== state.piece);
    play(others[Math.floor(Math.random() * others.length)]);
    return true;
  };

  // Keys come from the page's own focus alone, never from what the host's global hook saw.
  const onKeyDown = (event: KeyboardEvent) => {
    const isShortcut = event.ctrlKey || event.altKey || event.metaKey;
    // Only free play reads the keyboard, so that no key sounds twice.
    if (perf.mode !== 'free' || !event.isTrusted || isShortcut || !PIANO_KEY_BY_CODE.has(event.code)) {
      return;
    }
    // By the physical key, so that an input method changing the letter changes nothing.
    event.preventDefault();
    if (!event.repeat && !isQuiet() && perf.onComputerKeyDown(event.code, event.key)) {
      held.add(event.code);
    }
  };
  const onKeyUp = (event: KeyboardEvent) => {
    if (event.isTrusted && held.delete(event.code)) {
      perf.onComputerKeyUp(event.code);
    }
  };
  const onBlur = () => {
    releaseAll();
    show();
  };

  applySound();
  perf.setMode('free');
  void perf.synth.preload();
  stage.start();
  addEventListener('keydown', onKeyDown);
  addEventListener('keyup', onKeyUp);
  addEventListener('blur', onBlur);
  addEventListener('focus', show);
  desk.listener = {
    sound: applySound,
    privacy: hush,
    progress(data) {
      const saved = toState(data);
      if (isLoaded) {
        state.plays = saved.plays;
        return;
      }
      isLoaded = true;
      state = saved;
      void perf.loadPiece(state.piece);
      apply(state.mode);
      desk.keyboard(state.mode === 'free');
    },
    typed() {
      if (perf.mode === 'seamless' && !isQuiet()) {
        perf.onComputerKeyDown(TYPED, '');
      }
    },
  };
  hush();
  show();
  desk.load();

  return {
    pause: () => {
      isPaused = true;
      hush();
    },
    resume: () => {
      isPaused = false;
      hush();
    },
    close: () => {
      desk.listener = undefined;
      removeEventListener('keydown', onKeyDown);
      removeEventListener('keyup', onKeyUp);
      removeEventListener('blur', onBlur);
      removeEventListener('focus', show);
      releaseAll();
      stage.stop();
      stage.dispose();
      perf.dispose();
      root.remove();
    },
  };
}
