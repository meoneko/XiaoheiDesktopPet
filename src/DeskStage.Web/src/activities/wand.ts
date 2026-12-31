import './wand.css';
import { PerspectiveCamera, Vector3 } from 'three';
import type { KuroCatEngine3D } from '../../kurocat/src/catEngine3d';
import { TeaserWandBT } from '../../kurocat/src/teaserWandBT';
import type { TeaserWandVisualState } from '../../kurocat/src/teaserWandTypes';
import { TeaserWandComicVfx } from '../../kurocat/src/teaserWandVfx';
import type { Activity, ActivityModule } from '../deskActivities';
import { add, addButton } from './dom';
import { playPurr } from './wandPurr';
import { BOUNDS, CAT_BOX, SCREEN, clampCat, toArea, toScreen, visualsOf, waiting, type Point } from './wandScene';

export const size: ActivityModule['size'] = { width: 860, height: 560 };

// The longest a sulk takes to break, in seconds of waving. Upstream's grows with every sulk and has no end.
export const MAX_SULK_SEC = 12;
// The cat is drawn at this share of its size on the desk, so that there is room to run.
const CAT_ZOOM = 0.48;
// The middle of the body of the sitting cat, in the space of the scene.
const CAT_MIDDLE = new Vector3(0.02, 0.95, -0.02);
// What the cat finishes after the wand has left the window.
const IN_FLIGHT = ['pounce', 'bonk', 'rebound', 'catch', 'miss'];
// A feather at the pointer, hung by a string from a stick held below and to the right.
const WAND = `<svg width="150" height="110" viewBox="-20 -40 150 110">
<path d="M46 -30 L122 56" stroke="#8a5a34" stroke-width="7" stroke-linecap="round"/>
<path d="M46 -30 Q24 -30 3 -6" stroke="#6b6b6b" stroke-width="1.6" fill="none"/>
<g stroke="#fff8e8" stroke-width="1">
<ellipse cx="-6" cy="12" rx="6" ry="17" fill="#f43f5e" transform="rotate(34 -6 12)"/>
<ellipse cx="9" cy="14" rx="6" ry="18" fill="#facc15" transform="rotate(-24 9 14)"/>
<ellipse cx="1" cy="16" rx="6" ry="20" fill="#22d3ee" transform="rotate(4 1 16)"/></g>
<circle r="6" fill="#fb923c"/></svg>`;

export interface WandDesk {
  engine: Pick<KuroCatEngine3D,
    'setExternalRenderHook' | 'setDeskPeripheralsHidden' | 'setTeaserWandVisuals' | 'privacyMode' | 'hitTargets'>;
  sound(): number;
  exit(): void;
}

export function open(container: HTMLElement, desk: WandDesk): Activity {
  const { engine } = desk;
  const root = add(container, 'div', 'wand');
  const layer = add(root, 'div', 'wand-area');
  const tool = add(layer, 'div', 'wand-tool hidden');
  tool.innerHTML = WAND;
  const bar = add(root, 'div', 'wand-bar');
  const count = add(bar, 'span', '', 'Đã bắt 0 lần');
  addButton(bar, 'Đóng', () => desk.exit());

  const vfx = new TeaserWandComicVfx();
  vfx.mount(root);
  // The cat starts at the bottom, in the middle; all positions of the game are in pixels of the rules' screen.
  let cat: Point = { x: SCREEN.width / 2, y: BOUNDS.maxY };
  const rules = new TeaserWandBT(cat, {
    onCatch: (_target, board) => {
      count.textContent = `Đã bắt ${board.catchCount} lần`;
      playPurr(desk.sound());
    },
  }, { maxSulkSec: MAX_SULK_SEC });

  let wand: Point = { ...cat };
  let isWandIn = false;
  let isPaused = false;
  let facing: -1 | 1 = 1;
  let visuals: TeaserWandVisualState = waiting(facing);

  // Where upstream moves the window of the pet, the view of the camera moves, and the cat stays where it is in
  // the scene: its fur, paws, hats, shadow and marks go along without a change to the engine.
  const aim = (width: number, height: number) => {
    const camera = engine.hitTargets.camera as PerspectiveCamera;
    camera.clearViewOffset();
    camera.updateMatrixWorld();
    const middle = CAT_MIDDLE.clone().project(camera);
    const at = toArea(cat, { width, height });
    camera.setViewOffset(
      width, height,
      ((middle.x + 1) / 2) * width - at.x / CAT_ZOOM,
      ((1 - middle.y) / 2) * height - at.y / CAT_ZOOM,
      width / CAT_ZOOM, height / CAT_ZOOM,
    );
  };

  const frame = (dt: number) => {
    const area = { width: layer.clientWidth, height: layer.clientHeight };
    if (!area.width || !area.height) {
      return;
    }
    const isShielded = engine.privacyMode;
    tool.classList.toggle('hidden', !isWandIn || isShielded);
    if (!isPaused) {
      if (isShielded) {
        visuals = { ...waiting(facing), active: false };
      } else if (isWandIn || IN_FLIGHT.includes(rules.bb.state)) {
        const before = cat;
        const { desiredCatCenter } = rules.tick(wand, cat, dt, BOUNDS);
        cat = desiredCatCenter ? clampCat(desiredCatCenter) : cat;
        visuals = visualsOf(rules.bb, wand, before, cat, dt, facing);
        facing = visuals.facing;
      } else {
        visuals = waiting(facing);
      }
      engine.setTeaserWandVisuals(visuals);
    }
    aim(area.width, area.height);
    const at = toArea(cat, area);
    const box = toArea({ x: CAT_BOX.width, y: CAT_BOX.above + CAT_BOX.below }, area);
    vfx.step(visuals, isPaused ? 0 : dt, { x: at.x - box.x / 2, y: at.y - box.y / 2, width: box.x, height: box.y });
  };

  layer.addEventListener('pointermove', (event) => {
    const area = { width: layer.clientWidth, height: layer.clientHeight };
    wand = toScreen({ x: event.clientX, y: event.clientY }, area);
    isWandIn = true;
    tool.style.transform = `translate(${event.clientX}px, ${event.clientY}px) scale(${area.height / size.height})`;
  });
  layer.addEventListener('pointerleave', () => {
    isWandIn = false;
  });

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
      engine.setExternalRenderHook(null);
      engine.setTeaserWandVisuals({ ...waiting(facing), active: false });
      (engine.hitTargets.camera as PerspectiveCamera).clearViewOffset();
      engine.setDeskPeripheralsHidden(false);
      vfx.unmount();
      root.remove();
    },
  };
}
