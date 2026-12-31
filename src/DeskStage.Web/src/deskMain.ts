import './desk.css';
import { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import { DEFAULT_CAT_NAME_TAG } from '../kurocat/src/catNameTag';
import { resolveKeyByVk, type KeyboardLayoutId } from '../kurocat/src/keyboardLayout';
import { AccessoryStage3D } from '../kurocat/src/wardrobeAccessories';
import { hitZone } from './deskHitTest';
import { connectHostBridge } from './hostBridge';
import { createActivities } from './deskActivities';
import { createDeskInput } from './deskInput';
import { createKnitting } from './deskKnitting';
import { createDresser } from './deskOutfit';
import { createProgressSection } from './progressSection';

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
addEventListener('resize', () => engine.resize());

const dresser = createDresser(engine, new AccessoryStage3D(engine));
let isShown = false;
let isCovered = false;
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
    if (section === KNITTING) {
      knittingSection.received(revision, data);
    }
  },
  onSaved(section, revision, data, isSaved) {
    if (section === KNITTING) {
      knittingSection.saved(revision, data, isSaved);
    }
  },
  onSettings({ cat, loadout, keyboard, knitting: isKnittingOn }) {
    if (keyboard !== layout) {
      layout = keyboard;
      engine.setKeyboardConfig(layout, 'cat');
      engine.setTrackpad(layout === 'macbook');
    }
    engine.setCatSkin(cat);
    dresser.wear(loadout);
    isKnittingWanted = isKnittingOn;
    applyKnitting();
    engine.setNameTag({ ...DEFAULT_CAT_NAME_TAG, enabled: true, name: cat.name, withBell: true });
    engine.resize();
    if (!isCovered) {
      engine.start();
    }
    isShown = true;
  },
  onInput: input.apply,
  onInputReset: input.reset,
  onPrivacy(isShielded) {
    input.setShield(isShielded);
    engine.setPrivacyMode(isShielded);
  },
  onCompanionPose(isTyping, mood) {
    input.setAgentCoding(isTyping);
    if (mood) {
      input.restAgent();
      playMood[mood]();
    }
  },
  onGameGuard(isOn, covered) {
    // 0 leaves the frame rate to the engine.
    engine.setFpsCap(isOn ? 30 : 0);
    activities.setPaused(isOn);
    isCovered = covered;
    if (covered) {
      engine.stop();
    } else if (isShown) {
      engine.start();
    }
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
});

const activities = createActivities(
  { fishing: () => import('./activities/fishing') },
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

canvas.addEventListener('pointerdown', (event) => {
  if ((event.button !== 0) || (zoneAt(event.clientX / innerWidth, event.clientY / innerHeight) !== 'cat')) {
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
