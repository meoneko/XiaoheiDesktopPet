import './fishing.css';
import { DesktopFishingController } from '../../kurocat/src/fishingDesktop';
import { consumeFishingTreatOnSnapshot, type FishingSnapshot, type FishingTreatFlavor } from '../../kurocat/src/fishingTypes';
import type { Activity, ActivityModule } from '../deskActivities';
import { toSection, toSnapshot, tradeDuplicates, type FishingDesk } from '../fishingState';
import type { SectionData } from '../progressSection';
import type { Tank } from './aquarium';
import { add, addButton, TREATS } from './dom';

export const size: ActivityModule['size'] = { width: 640, height: 520 };

const LUCKY_CASTS = 3;
const RULE_NAMES = { focus: 'Tập trung', casual: 'Thư giãn' };
const PLAYER_NAMES = { companion: 'Mèo tự câu', manual: 'Tự tay câu' };
// How long the cat is left to enjoy a treat before fishing goes on.
const AFTERGLOW_MS = 2500;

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
  let tank: Tank | undefined;
  let isInTank = false;
  // A tank that was left again before its chunk arrived is not opened.
  let tankVisit = 0;

  const inner = add(bar, 'div', 'fishing-bar-inner');
  // One button for each switch, so that one row fits the window. It says what is on; a click switches.
  const rule = addButton(inner, '', () => {
    controller?.setRuleMode(controller.getSnapshot().ruleMode === 'casual' ? 'focus' : 'casual');
  });
  const player = addButton(inner, '', () => {
    controller?.setPlayMode(controller.getSnapshot().playMode === 'manual' ? 'companion' : 'manual');
  });
  const status = add(inner, 'span');
  const treats = TREATS.map(([flavor, name]) => ({ flavor, name, button: addButton(inner, name, () => feed(flavor)) }));
  addButton(inner, 'Bể cá', () => showTank());
  addButton(inner, 'Đóng', () => desk.exit());

  const showSwitch = (button: HTMLButtonElement, current: string, other: string) => {
    button.textContent = current;
    button.title = `Đang ${current}. Bấm để chuyển sang ${other}.`;
    button.ariaLabel = button.title;
  };

  const render = (snapshot: FishingSnapshot) => {
    const isCasual = snapshot.ruleMode === 'casual';
    const isManual = snapshot.playMode === 'manual';
    showSwitch(rule, RULE_NAMES[snapshot.ruleMode], RULE_NAMES[isCasual ? 'focus' : 'casual']);
    showSwitch(player, PLAYER_NAMES[snapshot.playMode], PLAYER_NAMES[isManual ? 'companion' : 'manual']);
    const casts = isCasual ? 'Không giới hạn' : `Còn ${snapshot.fishingCasts} lượt`;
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
    // Kept: it is what the tank shows and what fishing starts over from after it.
    data = section;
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

  // The tank takes the place of the scene: fishing is taken down, which gives back the cast on the line, and
  // the desk is not drawn, so only one WebGL context renders.
  function showTank() {
    if (!controller || treatPad || engine.privacyMode) {
      return;
    }
    controller.stop();
    persist();
    destroy();
    desk.holdEngine(true);
    isInTank = true;
    const visit = ++tankVisit;
    import('./aquarium')
      .then(({ openAquarium }) => {
        if (visit !== tankVisit) {
          return;
        }
        tank = openAquarium(container, {
          data: () => data ?? {},
          trade,
          back: showFishing,
          exit: () => desk.exit(),
        });
        tank.setPaused(isPaused);
      })
      .catch((error: unknown) => {
        console.warn('The aquarium did not open.', error);
        if (visit === tankVisit) {
          showFishing();
        }
      });
  }

  const leaveTank = () => {
    if (!isInTank) {
      return;
    }
    tankVisit += 1;
    isInTank = false;
    tank?.close();
    tank = undefined;
    desk.holdEngine(false);
  };

  function showFishing() {
    leaveTank();
    build();
  }

  // One section holds both the traded fish and the treats, so one save keeps or loses both.
  function trade() {
    if (!data || earned === undefined) {
      return;
    }
    data = tradeDuplicates(data, earned);
    saved = JSON.stringify(data);
    desk.save(data);
    tank?.update();
  }

  desk.listener = {
    // The host's data wins, so the scene starts over from it: after a clear or a refused save.
    progress(next) {
      data = next;
      if (isInTank) {
        tank?.update();
        return;
      }
      destroy();
      build();
    },
    casts(next) {
      const gained = next - (earned ?? next);
      earned = next;
      // Counted in when fishing starts over.
      if (isInTank) {
        return;
      }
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
    tank?.setPaused(paused);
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
      leaveTank();
      destroy();
      root.remove();
    },
  };
}
