import './fishing.css';
import { DesktopFishingController } from '../../kurocat/src/fishingDesktop';
import { consumeFishingTreatOnSnapshot, type FishingSnapshot, type FishingTreatFlavor } from '../../kurocat/src/fishingTypes';
import type { Activity, ActivityModule } from '../deskActivities';
import { toSection, toSnapshot, type FishingDesk } from '../fishingState';
import type { SectionData } from '../progressSection';

export const size: ActivityModule['size'] = { width: 640, height: 520 };

const LUCKY_CASTS = 3;
// How long the cat is left to enjoy a treat before fishing goes on.
const AFTERGLOW_MS = 2500;
const TREATS: [FishingTreatFlavor, string][] = [['chicken', 'Gà'], ['salmon', 'Cá hồi'], ['lobster', 'Tôm hùm']];

function add<K extends keyof HTMLElementTagNameMap>(parent: HTMLElement, tag: K, className = '', text = '') {
  const element = document.createElement(tag);
  element.className = className;
  element.textContent = text;
  parent.append(element);
  return element;
}

function addButton(parent: HTMLElement, text: string, onClick: () => void) {
  const button = add(parent, 'button', '', text);
  button.type = 'button';
  // Never focused, so that no key typed afterwards can press it again.
  button.addEventListener('mousedown', (event) => event.preventDefault());
  button.addEventListener('click', onClick);
  return button;
}

export function open(container: HTMLElement, desk: FishingDesk): Activity {
  const { engine } = desk;
  const root = add(container, 'div', 'fishing');
  const hud = add(root, 'canvas', 'fishing-hud hidden');
  const bar = add(root, 'div', 'fishing-bar hidden');
  // The scene asks for a crown prompt; the wardrobe is where a crown is chosen here.
  const crownPrompt = add(root, 'div', 'hidden');

  let data: SectionData | undefined;
  let earned: number | undefined;
  let controller: DesktopFishingController | undefined;
  let saved = '';
  let isPaused = false;
  let treatPad: HTMLElement | undefined;
  let treatEnd: ReturnType<typeof setTimeout> | undefined;

  const inner = add(bar, 'div', 'fishing-bar-inner');
  const focus = addButton(inner, 'Tập trung', () => controller?.setRuleMode('focus'));
  const casual = addButton(inner, 'Thư giãn', () => controller?.setRuleMode('casual'));
  const companion = addButton(inner, 'Mèo tự câu', () => controller?.setPlayMode('companion'));
  const manual = addButton(inner, 'Tự tay câu', () => controller?.setPlayMode('manual'));
  const status = add(inner, 'span');
  const treats = TREATS.map(([flavor, name]) => ({ flavor, name, button: addButton(inner, name, () => feed(flavor)) }));
  addButton(inner, 'Đóng', () => desk.exit());

  const render = (snapshot: FishingSnapshot) => {
    const isCasual = snapshot.ruleMode === 'casual';
    const isManual = snapshot.playMode === 'manual';
    focus.ariaPressed = String(!isCasual);
    casual.ariaPressed = String(isCasual);
    companion.ariaPressed = String(!isManual);
    manual.ariaPressed = String(isManual);
    const casts = isCasual ? 'Không giới hạn lượt' : `Còn ${snapshot.fishingCasts} lượt`;
    const luck = snapshot.luckyCastsLeft > 0 ? ` · May mắn ${snapshot.luckyCastsLeft}` : '';
    status.textContent = casts + luck;
    for (const { flavor, name, button } of treats) {
      button.textContent = `${name} ×${snapshot.treatBag[flavor]}`;
      button.disabled = snapshot.treatBag[flavor] < 1;
    }
    // A cat fishing by itself lets clicks through to the desktop.
    if (snapshot.active) {
      hud.style.pointerEvents = isManual ? 'auto' : 'none';
    }
  };

  const persist = () => {
    if (!controller || earned === undefined) {
      return;
    }
    const snapshot = controller.getSnapshot();
    render(snapshot);
    const section = toSection(snapshot, earned, controller.hasCastOnLine(), data?.traded);
    const text = JSON.stringify(section);
    if (text !== saved) {
      saved = text;
      desk.save(section);
    }
  };

  const dressed = (snapshot: FishingSnapshot): FishingSnapshot => ({
    ...snapshot,
    wearCrown: desk.headItem() === 'gold-crown',
    wearDiamondCrown: desk.headItem() === 'diamond-crown',
  });

  const run = (running: DesktopFishingController) => {
    engine.setExternalRenderHook((dt) => running.stepFrame(dt));
    running.start();
  };

  const build = () => {
    if (!data || earned === undefined) {
      return;
    }
    const snapshot = dressed(toSnapshot(data, earned));
    saved = JSON.stringify(toSection(snapshot, earned, false, data.traded));
    controller = new DesktopFishingController(engine, hud, bar, crownPrompt, snapshot, {
      onSnapshotChange: persist,
      onStartTreatFeeding: () => {},
      onExitRequested: () => desk.exit(),
      onWearCrownChange: () => {},
      hasCustomHeadAccessory: () => desk.headItem() !== null,
      isSoundMuted: () => isPaused || desk.sound() <= 0,
      getSoundVolume: () => desk.sound(),
    });
    controller.paused = isPaused;
    run(controller);
  };

  const endTreat = () => {
    if (!treatPad) {
      return;
    }
    clearTimeout(treatEnd);
    treatEnd = undefined;
    treatPad.remove();
    treatPad = undefined;
    engine.onTreatUpdate = null;
    engine.stopTreatMode();
  };

  const finishTreat = (eaten?: FishingTreatFlavor) => {
    endTreat();
    if (!controller) {
      return;
    }
    if (eaten) {
      const snapshot = controller.getSnapshot();
      consumeFishingTreatOnSnapshot(snapshot, eaten);
      controller.applySnapshotFromStore({ ...snapshot, luckyCastsLeft: LUCKY_CASTS });
    }
    run(controller);
  };

  // The scene and the treat cannot be on screen together, so fishing stops and gives the cast back.
  function feed(flavor: FishingTreatFlavor) {
    if (!controller || treatPad || engine.privacyMode) {
      return;
    }
    controller.stop();
    engine.setExternalRenderHook(null);
    engine.startTreatMode(flavor);
    const fedBefore = engine.getTreatStatus().fedCount;
    const pad = add(root, 'div', 'fishing-treat');
    treatPad = pad;
    add(pad, 'span', '', 'Giữ chuột và đưa thanh thưởng tới miệng mèo');
    addButton(pad, 'Thôi', () => finishTreat());
    for (const type of ['pointermove', 'pointerdown', 'pointerup'] as const) {
      pad.addEventListener(type, (event) => engine.setTreatPointer(event.clientX, event.clientY, event.buttons === 1));
    }
    engine.onTreatUpdate = ({ fedCount }) => {
      if (fedCount > fedBefore) {
        treatEnd ??= setTimeout(() => finishTreat(flavor), AFTERGLOW_MS);
      }
    };
  }

  const destroy = () => {
    const old = controller;
    if (!old) {
      return;
    }
    // Forgotten first: what it says while it is taken down must not be saved over the section.
    controller = undefined;
    endTreat();
    old.dispose();
    engine.setExternalRenderHook(null);
    engine.onExternalResourcesDisposed();
  };

  desk.listener = {
    // The host's data wins, so the scene starts over from it: after a clear or a refused save.
    progress(next) {
      data = next;
      destroy();
      build();
    },
    casts(next) {
      const gained = next - (earned ?? next);
      earned = next;
      if (!controller) {
        build();
      } else if (gained !== 0) {
        const snapshot = controller.getSnapshot();
        const fishingCasts = Math.max(0, snapshot.fishingCasts + gained);
        controller.applySnapshotFromStore({ ...snapshot, fishingCasts });
        if (gained > 0) {
          controller.notifyEarnedCast(gained);
        }
      }
    },
    sound: () => controller?.refreshSound(),
    outfit: () => controller?.applySnapshotFromStore(dressed(controller.getSnapshot())),
  };
  desk.load();

  const setPaused = (paused: boolean) => {
    isPaused = paused;
    if (controller) {
      controller.paused = paused;
      controller.refreshSound();
    }
  };

  return {
    pause: () => setPaused(true),
    resume: () => setPaused(false),
    close: () => {
      desk.listener = undefined;
      destroy();
      root.remove();
    },
  };
}
