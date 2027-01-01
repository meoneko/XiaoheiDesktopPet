import './piano.css';
import type { KuroCatEngine3D } from '../../kurocat/src/catEngine3d';
import { ClassicalPianoPerformance, PIANO_KEY_BY_CODE } from '../../kurocat/src/piano/pianoAudio';
import { PianoStage3D } from '../../kurocat/src/piano/pianoStage3d';
import type { Activity, ActivityModule } from '../deskActivities';
import { add, addButton } from './dom';

export const size: ActivityModule['size'] = { width: 640, height: 520 };

// Upstream's level at full effects.
const FULL_VOLUME = 0.84;

export interface PianoDesk {
  engine: KuroCatEngine3D;
  canvas: HTMLCanvasElement;
  sound(): number;
  exit(): void;
  listener?: { sound(): void; privacy(): void };
}

export function open(container: HTMLElement, desk: PianoDesk): Activity {
  const { engine } = desk;
  const perf = new ClassicalPianoPerformance();
  const stage = new PianoStage3D(engine, desk.canvas, perf);
  const root = add(container, 'div', 'piano');
  const hint = add(root, 'div', 'piano-hint', 'Hụt nốt? Tắt gõ tiếng Việt (Ctrl+Shift).');
  const bar = add(root, 'div', 'piano-bar');
  const status = add(bar, 'span', 'piano-status');
  // The keys held down, so that their releases are passed on and nothing else is.
  const held = new Set<string>();
  let isPaused = false;
  let wasPlaying = false;

  const isQuiet = () => isPaused || engine.privacyMode;
  const show = () => {
    const isFree = perf.mode === 'free';
    const isListening = document.hasFocus();
    status.textContent = !isFree ? 'Mèo đang đàn Für Elise'
      : isListening ? 'Đang nghe bàn phím' : 'Không nghe bàn phím, bấm vào đàn';
    status.classList.toggle('listening', isFree && isListening);
    status.classList.toggle('deaf', isFree && !isListening);
    hint.classList.toggle('hidden', !isFree);
    hint.hidden = !isFree;
    free.ariaPressed = String(isFree);
    auto.ariaPressed = String(!isFree);
  };
  const releaseAll = () => {
    held.forEach((code) => perf.onComputerKeyUp(code));
    held.clear();
    // The cat's own playing goes on without the keyboard; what the user struck does not ring on.
    if (perf.mode === 'free') {
      perf.synth.allNotesOff();
    }
  };
  const choose = (mode: 'free' | 'listen') => {
    if (mode !== perf.mode) {
      releaseAll();
      if (mode === 'listen') {
        perf.synth.unlock();
        perf.restartPiece();
      }
      perf.setMode(mode);
    }
    show();
  };
  // A fullscreen app and the Privacy Shield stop the music; it goes on from where it was.
  const hush = () => {
    if (isQuiet()) {
      releaseAll();
      if (perf.mode === 'listen' && perf.catAutoPlaying) {
        wasPlaying = true;
        perf.toggleAutoPlay();
      }
      perf.synth.allNotesOff();
    } else if (wasPlaying) {
      wasPlaying = false;
      if (perf.mode === 'listen') {
        perf.toggleAutoPlay();
      }
    }
    stage.setPrivacyMode(engine.privacyMode);
  };

  const free = addButton(bar, 'Tự chơi', () => choose('free'));
  const auto = addButton(bar, 'Mèo đàn', () => choose('listen'));
  addButton(bar, 'Đóng', () => desk.exit());

  // Keys come from the page's own focus alone, never from what the host's global hook saw.
  const onKeyDown = (event: KeyboardEvent) => {
    const isShortcut = event.ctrlKey || event.altKey || event.metaKey;
    if (!event.isTrusted || isShortcut || !PIANO_KEY_BY_CODE.has(event.code)) {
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
  const applySound = () => {
    const gain = desk.sound();
    perf.synth.setVolume(FULL_VOLUME * gain);
    perf.synth.setMuted(gain === 0);
  };

  applySound();
  perf.setMode('free');
  void perf.loadPiece('fur-elise');
  void perf.synth.preload();
  stage.start();
  addEventListener('keydown', onKeyDown);
  addEventListener('keyup', onKeyUp);
  addEventListener('blur', onBlur);
  addEventListener('focus', show);
  desk.listener = { sound: applySound, privacy: hush };
  hush();
  show();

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
