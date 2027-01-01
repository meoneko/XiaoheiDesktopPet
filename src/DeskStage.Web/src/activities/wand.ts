import './wand.css';
import type { KuroCatEngine3D } from '../../kurocat/src/catEngine3d';
import { TeaserWandBT } from '../../kurocat/src/teaserWandBT';
import type { TeaserWandVisualState } from '../../kurocat/src/teaserWandTypes';
import { TeaserWandComicVfx } from '../../kurocat/src/teaserWandVfx';
import type { Activity, ActivityModule } from '../deskActivities';
import type { WandView } from '../hostBridge';
import { add, addButton } from './dom';
import { playPurr } from './wandPurr';
import { boundsOf, centreOf, isOverBar, isOverWindow, visualsOf, waiting, type Point } from './wandScene';

// The window of the cat stays as it is and moves over the screen.
export const size: ActivityModule['size'] = undefined;

// The longest a sulk takes to break, in seconds of waving. Upstream's grows with every sulk and has no end.
export const MAX_SULK_SEC = 12;
// What the cat finishes after the wand has left.
const IN_FLIGHT = ['pounce', 'bonk', 'rebound', 'catch', 'miss'];

export interface WandDesk {
  engine: Pick<KuroCatEngine3D,
    'setExternalRenderHook' | 'setDeskPeripheralsHidden' | 'setTeaserWandVisuals' | 'privacyMode'>;
  sound(): number;
  // Asks the host to put the window's corner there.
  move(x: number, y: number): void;
  exit(): void;
  listener?: { view(view: WandView): void };
}

export function open(container: HTMLElement, desk: WandDesk): Activity {
  const { engine } = desk;
  const root = add(container, 'div', 'wand');
  const bar = add(root, 'div', 'wand-bar hidden');
  const count = add(bar, 'span', '', 'Đã bắt 0 lần');
  addButton(bar, 'Đóng', () => desk.exit());

  const vfx = new TeaserWandComicVfx();
  vfx.mount();

  let view: WandView | undefined;
  // The middle of the window, in the pixels of the screen that the rules count in.
  let cat: Point | undefined;
  let rules: TeaserWandBT | undefined;
  let wand: Point | undefined;
  let isPaused = false;
  let facing: -1 | 1 = 1;
  let visuals: TeaserWandVisualState = waiting(facing);

  const start = (at: Point) => new TeaserWandBT(at, {
    onCatch: (_target, board) => {
      count.textContent = `Đã bắt ${board.catchCount} lần`;
      playPurr(desk.sound());
    },
  }, { maxSulkSec: MAX_SULK_SEC });

  const play = (dt: number, screen: WandView, from: Point) => {
    const { pointer } = screen;
    // The wand keeps its last place while it is away, for a cat that is still in the air.
    wand = pointer ?? wand;
    rules ??= start(from);
    const isCalled = (pointer !== null) && !isOverBar(screen, pointer);
    if (!wand || !(isCalled || IN_FLIGHT.includes(rules.bb.state))) {
      visuals = waiting(facing);
      return;
    }

    const bounds = boundsOf(screen);
    const { desiredCatCenter } = rules.tick(wand, from, dt, bounds);
    if (desiredCatCenter) {
      cat = {
        x: Math.max(bounds.minX, Math.min(bounds.maxX, desiredCatCenter.x)),
        y: Math.max(bounds.minY, Math.min(bounds.maxY, desiredCatCenter.y)),
      };
      if ((cat.x !== from.x) || (cat.y !== from.y)) {
        desk.move(cat.x - screen.width / 2, cat.y - screen.height / 2);
      }
    }
    visuals = visualsOf(rules.bb, screen, wand, from, cat ?? from, dt, facing);
    facing = visuals.facing;
  };

  // Once a frame, so the host is asked for one place a frame at the most.
  const frame = (dt: number) => {
    if (!isPaused) {
      if (engine.privacyMode) {
        visuals = { ...waiting(facing), active: false };
      } else if (view && cat) {
        play(dt, view, cat);
      }
      engine.setTeaserWandVisuals(visuals);
    }
    vfx.step(visuals, isPaused ? 0 : dt);
  };

  desk.listener = {
    view(next) {
      view = next;
      // From then on the page leads and the window follows.
      cat ??= centreOf(next);
      bar.classList.toggle('hidden', !isOverWindow(next, next.pointer));
    },
  };
  engine.setDeskPeripheralsHidden(true);
  engine.setExternalRenderHook(frame);

  return {
    pause: () => {
      isPaused = true;
    },
    resume: () => {
      isPaused = false;
    },
    close: () => {
      desk.listener = undefined;
      engine.setExternalRenderHook(null);
      engine.setTeaserWandVisuals({ ...waiting(facing), active: false });
      engine.setDeskPeripheralsHidden(false);
      vfx.unmount();
      root.remove();
    },
  };
}
