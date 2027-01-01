import type { TeaserWandBlackboard } from '../../kurocat/src/teaserWandBT';
import type { TeaserWandVisualState } from '../../kurocat/src/teaserWandTypes';
import type { WandView } from '../hostBridge';

export interface Point {
  x: number;
  y: number;
}

const clamp = (value: number, low: number, high: number) => Math.max(low, Math.min(high, value));

// The strip at the bottom of the window where the bar with Đóng is. The cat waits while the pointer is on it,
// or the window would run off with the button.
const BAR_HEIGHT = 44;

export const centreOf = ({ left, top, width, height }: WandView): Point => ({ x: left + width / 2, y: top + height / 2 });

// Where the middle of the window may be, so that all of the window stays in the work area.
export const boundsOf = ({ areaWidth, areaHeight, width, height }: WandView) => ({
  minX: width / 2,
  maxX: areaWidth - width / 2,
  minY: height / 2,
  maxY: areaHeight - height / 2,
});

export const isOverWindow = ({ left, top, width, height }: WandView, pointer: Point | null) => (pointer !== null)
  && (pointer.x >= left) && (pointer.x < left + width) && (pointer.y >= top) && (pointer.y < top + height);

export const isOverBar = (view: WandView, pointer: Point) =>
  isOverWindow(view, pointer) && (pointer.y >= view.top + view.height - BAR_HEIGHT);

// The cat with no wand in the window: it sits and waits.
export const waiting = (facing: -1 | 1): TeaserWandVisualState => ({
  active: true,
  btState: 'watch',
  moodTier: 'calm',
  aloof: false,
  stalkMode: 'crouch_wiggle',
  stalkProgress: 0,
  creepStep: 0,
  maxCreepSteps: 0,
  trajectory: 'parabola',
  pounceProgress: 0,
  facing,
  velX: 0,
  velY: 0,
  isDrifting: false,
  isSkidding: false,
  gazeX: 0,
  gazeYUp: 0,
});

// The sums of upstream's controller: gaze, velocity, facing, skid and drift, from which the engine poses the cat.
export function visualsOf(
  board: TeaserWandBlackboard, screen: WandView, wand: Point, before: Point, cat: Point, dt: number,
  lastFacing: -1 | 1,
): TeaserWandVisualState {
  const { state } = board;
  const isAloof = (state === 'watch') && (board.watchMode === 'aloof');
  let gazeX = clamp((wand.x - cat.x) / 280, -1, 1);
  let gazeYUp = clamp((cat.y - wand.y) / 240, -1, 1);
  if (isAloof) {
    // Looks the other way, ignoring the player.
    const away = gazeX >= 0 ? -0.92 : 0.92;
    gazeX = Math.abs(gazeX) < 0.22 ? away : clamp(-gazeX * 1.15, -1, 1);
    gazeYUp = clamp(-gazeYUp * 0.75, -0.75, 0.75);
  }

  const vx = (cat.x - before.x) / dt;
  const vy = (cat.y - before.y) / dt;
  const referenceSpeed = Math.max(900, Math.hypot(screen.areaWidth, screen.areaHeight) * 0.65);
  let facing = lastFacing;
  if ((state === 'pounce') || (state === 'chase')) {
    if (Math.abs(vx) > 65) {
      facing = vx >= 0 ? 1 : -1;
    }
  } else if (Math.abs(wand.x - cat.x) > 24) {
    facing = wand.x >= cat.x ? 1 : -1;
  }

  const pounceProgress = state === 'pounce' ? clamp(board.pounceElapsed / Math.max(0.05, board.pounceDuration), 0, 1) : 0;
  const speed = Math.hypot(vx, vy);
  const toWand = Math.hypot(wand.x - cat.x, wand.y - cat.y);
  // A turn in the chase: the cat still slides one way while the wand is another.
  const isDrifting = (state === 'chase') && (speed > 280) && (toWand > 30)
    && ((vx * (wand.x - cat.x) + vy * (wand.y - cat.y)) / (speed * toWand) < 0.35);

  return {
    active: true,
    btState: state,
    moodTier: board.moodTier,
    aloof: isAloof,
    stalkMode: board.stalkMode,
    stalkProgress: board.stalkProgress,
    creepStep: board.creepStep,
    maxCreepSteps: board.maxCreepSteps,
    trajectory: board.trajectory,
    pounceProgress,
    facing,
    velX: clamp(vx / referenceSpeed, -1, 1),
    velY: clamp(vy / referenceSpeed, -1, 1),
    isDrifting,
    isSkidding: (state === 'pounce') && (board.trajectory === 'overshoot') && (pounceProgress > 0.58),
    gazeX,
    gazeYUp,
  };
}
