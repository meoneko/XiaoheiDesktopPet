import './desk.css';
import { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import { DEFAULT_CAT_NAME_TAG } from '../kurocat/src/catNameTag';
import { resolveKeyByVk, type KeyboardLayoutId } from '../kurocat/src/keyboardLayout';
import { AccessoryStage3D } from '../kurocat/src/wardrobeAccessories';
import type { CafeDesk } from './cafeState';
import { hitZone } from './deskHitTest';
import { connectHostBridge } from './hostBridge';
import { createActivities } from './deskActivities';
import { createDeskInput } from './deskInput';
import { createKnitting } from './deskKnitting';
import { createDresser } from './deskOutfit';
import type { FishingDesk } from './fishingState';
import type { PianoDesk } from './pianoState';
import { createProgressSection } from './progressSection';
import type { WandDesk } from './activities/wand';

declare global {
  interface Window {
    chrome: { webview: Parameters<typeof connectHostBridge>[0] };
  }
}

const canvas = document.querySelector('canvas')!;
const engine = new KuroCatEngine3D(canvas, { embedded: false });
engine.showKeyBubbles = false;
engine.setRenderStyle('3d');
engine.setPurrAllowed(false);
let layout: KeyboardLayoutId = '65';
engine.setKeyboardConfig(layout, 'cat');
// Knitting keeps the cat awake, at many times the CPU of a sleeping one, so it waits for the setting.
engine.setKnittingEnabled(false);
const KNITTING = 'knitting';
const FISHING = 'fishing';
const CAFE = 'cafe';
const WAND = 'wand';
const PIANO = 'piano';
addEventListener('resize', () => engine.resize());

const dresser = createDresser(engine, new AccessoryStage3D(engine));
let isShown = false;
let isCovered = false;
let isEngineHeld = false;
let isGameOn = false;
let isSlowed = false;
// 0 leaves the frame rate to the engine.
const capFrames = () => engine.setFpsCap(isGameOn || isSlowed ? 30 : 0);
// Draws unless a fullscreen app covers the window or an activity draws in place of the desk.
const runEngine = () => {
  if (isCovered || isEngineHeld) {
    engine.stop();
  } else if (isShown) {
    engine.start();
  }
};
const input = createDeskInput(engine, (vk) => resolveKeyByVk(vk, layout) !== null);
// About four strokes a second.
setInterval(input.tick, 120);
const playMood = {
  happy: () => engine.triggerHappyDemo(6),
  love: () => engine.callCatByName(),
  celebrate: () => engine.triggerCheerDemo(),
  // The engine has no sad face; dozing is its drooping one.
  sad: () => engine.triggerDozeDemo(),
  angry: () => engine.triggerCrossDemo(),
  surprised: () => engine.triggerCuriousDemo(),
  sleepy: () => engine.triggerYawnDemo(),
};
const activityRoot = document.querySelector<HTMLElement>('#activity')!;
let isKnittingWanted = false;
let isBusy = false;
let effectsGain = 0;
let headItem: string | null = null;
// Knitting and an activity never run together.
const applyKnitting = () => engine.setKnittingEnabled(isKnittingWanted && !isBusy);
const zoneAt = (x: number, y: number) => {
  // What an activity draws counts as solid, or its clicks would pass through the window.
  if (activityRoot.contains(document.elementFromPoint(x * innerWidth, y * innerHeight))) {
    return 'cat';
  }
  return isShown ? hitZone(engine.hitTargets, x, y) : 'none';
};

const bridge = connectHostBridge(window.chrome.webview, {
  onProgress(section, revision, data) {
    sections[section]?.received(revision, data);
  },
  onSaved(section, revision, data, isSaved) {
    sections[section]?.saved(revision, data, isSaved);
  },
  onSettings({ cat, loadout, keyboard, knitting: isKnittingOn }) {
    if (keyboard !== layout) {
      layout = keyboard;
      engine.setKeyboardConfig(layout, 'cat');
      engine.setTrackpad(layout === 'macbook');
    }
    engine.setCatSkin(cat);
    dresser.wear(loadout);
    headItem = loadout.headTop;
    fishingDesk.listener?.outfit();
    cafeDesk.listener?.outfit();
    isKnittingWanted = isKnittingOn;
    applyKnitting();
    engine.setNameTag({ ...DEFAULT_CAT_NAME_TAG, enabled: true, name: cat.name, withBell: true });
    engine.resize();
    isShown = true;
    runEngine();
  },
  onInput: input.apply,
  onInputReset: input.reset,
  onPrivacy(isShielded) {
    input.setShield(isShielded);
    engine.setPrivacyMode(isShielded);
    pianoDesk.listener?.privacy();
  },
  onCompanionPose(isTyping, mood) {
    input.setAgentCoding(isTyping);
    if (mood) {
      input.restAgent();
      playMood[mood]();
    }
  },
  onGameGuard(isOn, covered) {
    isGameOn = isOn;
    capFrames();
    activities.setPaused(isOn);
    isCovered = covered;
    runEngine();
  },
  onHitTest(x, y) {
    const zone = zoneAt(x, y);
    // A drag region moves the window and gets no click, so it is one only while the cursor is over the desk.
    // The window of an activity does not move.
    document.body.classList.toggle('draggable', (zone === 'desk') && !isBusy);
    return zone;
  },
  onOpenActivity: (id) => activities.open(id),
  onCloseActivity: () => activities.close(),
  onCasts: (earned) => fishingDesk.listener?.casts(earned),
  onSound(effects) {
    effectsGain = effects;
    fishingDesk.listener?.sound();
    cafeDesk.listener?.sound();
    pianoDesk.listener?.sound();
  },
  onTyped() {
    cafeDesk.listener?.typed();
    pianoDesk.listener?.typed();
  },
  onWandView: (view) => wandDesk.listener?.view(view),
});

const fishingSection = createProgressSection(
  {
    load: () => bridge.loadProgress(FISHING),
    save: (revision, data) => bridge.saveProgress(FISHING, revision, data),
  },
  (data) => fishingDesk.listener?.progress(data),
);
const fishingDesk: FishingDesk = {
  engine,
  load: fishingSection.load,
  save: fishingSection.save,
  sound: () => effectsGain,
  headItem: () => headItem,
  holdEngine(isHeld) {
    isEngineHeld = isHeld;
    canvas.style.visibility = isHeld ? 'hidden' : '';
    runEngine();
  },
  exit() {
    activities.close();
    bridge.activityChanged(FISHING, false);
  },
};

const cafeSection = createProgressSection(
  {
    load: () => bridge.loadProgress(CAFE),
    save: (revision, data) => bridge.saveProgress(CAFE, revision, data),
  },
  (data) => cafeDesk.listener?.progress(data),
);
const cafeDesk: CafeDesk = {
  engine,
  load: cafeSection.load,
  save: cafeSection.save,
  sound: () => effectsGain,
  headItem: () => headItem,
  exit() {
    activities.close();
    bridge.activityChanged(CAFE, false);
  },
};

const wandDesk: WandDesk = {
  engine,
  sound: () => effectsGain,
  move: (x, y) => bridge.requestPlace(x, y),
  exit() {
    activities.close();
    bridge.activityChanged(WAND, false);
  },
};

const pianoSection = createProgressSection(
  {
    load: () => bridge.loadProgress(PIANO),
    save: (revision, data) => bridge.saveProgress(PIANO, revision, data),
  },
  (data) => pianoDesk.listener?.progress(data),
);
const pianoDesk: PianoDesk = {
  engine,
  canvas,
  load: pianoSection.load,
  save: pianoSection.save,
  sound: () => effectsGain,
  keyboard: (isHeld) => bridge.requestKeyboard(isHeld),
  exit() {
    activities.close();
    bridge.activityChanged(PIANO, false);
  },
};

const activities = createActivities(
  {
    fishing: async () => {
      const { size, open } = await import('./activities/fishing');
      return { size, open: (container) => open(container, fishingDesk) };
    },
    cafe: async () => {
      const { size, open } = await import('./activities/cafe');
      return { size, open: (container) => open(container, cafeDesk) };
    },
    wand: async () => {
      const { size, open } = await import('./activities/wand');
      return { size, open: (container) => open(container, wandDesk) };
    },
    piano: async () => {
      const { size, open } = await import('./activities/piano');
      return {
        size,
        // At 30 frames a second while open: the concert grand at every refresh is past the budget.
        open(container) {
          const piano = open(container, pianoDesk);
          isSlowed = true;
          capFrames();
          return {
            ...piano,
            close() {
              piano.close();
              isSlowed = false;
              capFrames();
            },
          };
        },
      };
    },
  },
  activityRoot,
  bridge,
  (busy) => {
    isBusy = busy;
    if (busy) {
      document.body.classList.remove('draggable');
    }
    applyKnitting();
  },
);

const knitting = createKnitting(engine, (data) => knittingSection.save(data), dresser.celebrate);
const knittingSection = createProgressSection(
  {
    load: () => bridge.loadProgress(KNITTING),
    save: (revision, data) => bridge.saveProgress(KNITTING, revision, data),
  },
  knitting.adopt,
);
knittingSection.load();
const sections: Record<string, ReturnType<typeof createProgressSection>> = {
  [KNITTING]: knittingSection,
  [FISHING]: fishingSection,
  [CAFE]: cafeSection,
  [PIANO]: pianoSection,
};

canvas.addEventListener('pointerdown', (event) => {
  // A click on the piano plays a key; it is not a pat.
  if (pianoDesk.listener || (event.button !== 0) || (zoneAt(event.clientX / innerWidth, event.clientY / innerHeight) !== 'cat')) {
    return;
  }
  // The paws are not among the parts the engine knows as the cat.
  if (!engine.onCatTapAtClientPoint(event.clientX, event.clientY)) {
    engine.applyRemoteTap('body');
  }
  bridge.catPetted();
});
addEventListener('contextmenu', (event) => {
  event.preventDefault();
  bridge.menuRequested();
});
