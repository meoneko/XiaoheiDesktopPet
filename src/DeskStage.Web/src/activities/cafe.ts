import './cafe.css';
import { CatCafeController3D } from '../../kurocat/src/catCafe3d';
import { LatteArtStudioOverlay } from '../../kurocat/src/catCafeLatteArt';
import {
  CAFE_DRINKS,
  getCafeDrinkSpec,
  rollCafeDay,
  type CafeAmbientMode,
  type CafeBrewPhase,
  type CafeRuntimeSnapshot,
} from '../../kurocat/src/catCafeTypes';
import { toSection, toState, type CafeDesk } from '../cafeState';
import type { Activity, ActivityModule } from '../deskActivities';
import { add, addButton } from './dom';

export const size: ActivityModule['size'] = { width: 560, height: 480 };

const PHASE_NAMES: Record<CafeBrewPhase, string> = {
  grinding: 'Đang xay',
  pouring: 'Đang rót',
  frothing: 'Đang đánh bọt',
  serving: 'Xong rồi',
  waiting: 'Khay đầy',
  sipping: 'Đang uống',
};
const AMBIENT_NAMES: Record<CafeAmbientMode, string> = { off: 'tắt', rain: 'mưa', purr: 'mèo rừ', fire: 'lò sưởi' };
// How often the date is looked at, so that the counts of today start over at midnight.
const DAY_CHECK_MS = 1000;
// The cups of today that the menu names.
const SHOWN_LOG = 3;

export function open(container: HTMLElement, desk: CafeDesk): Activity {
  const { engine } = desk;
  const root = add(container, 'div', 'cafe');
  const hud = add(root, 'canvas', 'cafe-hud');
  const menu = add(root, 'div', 'cafe-menu hidden');
  const studioHost = add(root, 'div', 'cafe-studio hidden');
  const bar = add(root, 'div', 'cafe-bar');

  let controller: CatCafeController3D | undefined;
  let saved = '';
  let isPaused = false;

  const toggleMenu = () => {
    menu.classList.toggle('hidden');
    renderMenu();
  };
  const status = addButton(bar, '', toggleMenu);
  status.className = 'cafe-status';
  const fill = add(status, 'span', 'cafe-fill');
  const statusText = add(status, 'span', 'cafe-status-text');
  const art = addButton(bar, 'Vẽ bọt', () => {
    if (controller?.canInterveneLatteArt()) {
      openStudio();
    }
  });
  art.hidden = true;
  const cups = addButton(bar, '', toggleMenu);
  const ambient = addButton(bar, '', () => {
    syncSound();
    controller?.cycleAmbientMode();
  });
  addButton(bar, 'Đóng', () => desk.exit());

  const head = add(menu, 'div', 'cafe-menu-head');
  const collected = add(head, 'span');
  const random = addButton(head, 'Pha ngẫu nhiên', () => {
    controller?.setSelectedDrink('auto');
    toggleMenu();
  });
  const grid = add(menu, 'div', 'cafe-menu-grid');
  const items = CAFE_DRINKS.map((drink) => {
    const button = addButton(grid, '', () => {
      controller?.setSelectedDrink(drink.id);
      toggleMenu();
    });
    add(button, 'b', '', drink.name);
    add(button, 'small', '', drink.note);
    return { drink, button, count: add(button, 'i') };
  });
  const log = add(menu, 'div', 'cafe-menu-log');

  function renderMenu() {
    const state = controller?.persisted;
    if (!state) {
      return;
    }
    const known = Object.keys(state.drinkCounts).length;
    collected.textContent = `Đã pha ${known}/${CAFE_DRINKS.length} món, tổng ${state.totalCups} ly`;
    random.ariaPressed = String(state.selectedDrinkId === 'auto');
    for (const { drink, button, count } of items) {
      button.ariaPressed = String(state.selectedDrinkId === drink.id);
      const made = state.drinkCounts[drink.id] ?? 0;
      count.textContent = made > 0 ? `×${made}` : '';
    }
    const recent = state.todayLog
      .slice(0, SHOWN_LOG)
      .map(({ drinkId, time }) => `${time} ${getCafeDrinkSpec(drinkId).name}`);
    log.textContent = recent.length > 0 ? `Gần đây: ${recent.join(', ')}` : 'Hôm nay chưa pha ly nào';
  }

  const render = (snapshot: CafeRuntimeSnapshot) => {
    const { phase, currentDrink, sippingDrink } = snapshot;
    const drink = phase === 'sipping' ? sippingDrink : currentDrink;
    const text = phase === 'waiting' ? 'Khay đầy, mời mèo uống' : `${PHASE_NAMES[phase]}: ${drink?.name}`;
    statusText.textContent = text;
    status.title = text;
    fill.style.width = `${Math.round(snapshot.progress * 100)}%`;
    art.hidden = !(phase === 'frothing' && currentDrink.latteArt);
    cups.textContent = `Hôm nay ${snapshot.todayCups} ly`;
    ambient.textContent = `Tiếng nền: ${AMBIENT_NAMES[snapshot.ambientMode]}`;
  };

  const studio = new LatteArtStudioOverlay(studioHost, {
    onStrokeSound: () => controller?.audio.playPourDrop(),
    onComplete: (canvas, isDrawn) => controller?.applyInteractiveLatteArt(canvas, isDrawn),
    onCancel: () => controller?.setInteractiveLattePaused(false),
  });

  function openStudio() {
    if (!controller || engine.privacyMode) {
      return;
    }
    menu.classList.add('hidden');
    controller.setInteractiveLattePaused(true);
    studio.show(controller.getSnapshot().currentDrink);
  }

  function syncSound() {
    controller?.audio.setVolume(desk.sound(), isPaused || desk.sound() <= 0);
  }

  const persist = () => {
    if (!controller) {
      return;
    }
    const section = toSection(controller.persisted);
    const text = JSON.stringify(section);
    if (text !== saved) {
      saved = text;
      desk.save(section);
    }
    render(controller.getSnapshot());
    renderMenu();
  };

  const destroy = () => {
    const old = controller;
    if (!old) {
      return;
    }
    // Forgotten first: what it says while it is taken down must not be saved over the section.
    controller = undefined;
    studio.close(true);
    old.dispose();
    engine.setExternalRenderHook(null);
    engine.onExternalResourcesDisposed();
  };

  // A point of the window as fractions of the scene, which the café takes its clicks in.
  const atScene = (event: PointerEvent, act: (x: number, y: number) => void) => {
    const rect = hud.getBoundingClientRect();
    if (rect.width > 0 && rect.height > 0 && studioHost.classList.contains('hidden')) {
      act((event.clientX - rect.left) / rect.width, (event.clientY - rect.top) / rect.height);
    }
  };
  hud.addEventListener('pointerdown', (event) => {
    if (event.button !== 0) {
      return;
    }
    if (!menu.classList.contains('hidden')) {
      menu.classList.add('hidden');
      return;
    }
    atScene(event, (x, y) => controller?.onDesktopClick(x, y));
  });
  hud.addEventListener('pointermove', (event) => atScene(event, (x, y) => controller?.onDesktopPointerMove(x, y)));
  hud.addEventListener('pointerleave', () => controller?.clearPointerHover());

  const dayCheck = setInterval(() => {
    if (controller && rollCafeDay(controller.persisted)) {
      persist();
    }
  }, DAY_CHECK_MS);

  desk.listener = {
    // The host's data wins, so the café starts over from it: after a clear or a refused save.
    progress(data) {
      destroy();
      const state = toState(data);
      saved = JSON.stringify(toSection(state));
      controller = new CatCafeController3D(engine, hud, state);
      controller.paused = isPaused;
      controller.hideBeret = desk.headItem() !== null;
      controller.isPrivacyActive = () => engine.privacyMode;
      controller.onPersist = persist;
      controller.onSnapshot = render;
      controller.onOpenLatteStudio = openStudio;
      syncSound();
      controller.start();
      renderMenu();
    },
    sound: syncSound,
    outfit() {
      if (controller) {
        controller.hideBeret = desk.headItem() !== null;
      }
    },
    typed: () => controller?.onTypingActivity(),
  };
  desk.load();

  const setPaused = (paused: boolean) => {
    isPaused = paused;
    if (controller) {
      controller.paused = paused;
      syncSound();
    }
  };

  return {
    pause: () => setPaused(true),
    resume: () => setPaused(false),
    close: () => {
      desk.listener = undefined;
      clearInterval(dayCheck);
      destroy();
      root.remove();
    },
  };
}
