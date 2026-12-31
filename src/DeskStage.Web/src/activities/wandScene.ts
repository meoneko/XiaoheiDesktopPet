import type { TeaserWandBlackboard } from '../../kurocat/src/teaserWandBT';
import type { TeaserWandVisualState } from '../../kurocat/src/teaserWandTypes';

export interface Point {
  x: number;
  y: number;
}

// The rules count in pixels of a full screen: catch radius, longest jump, chase speeds. The play area stands
// for such a screen at half its size, so positions are scaled on their way in and out.
export const SCREEN = { width: 1720, height: 1120 };
// What the cat needs around the middle of its body, in pixels of that screen: its width, the room above it for
// the tallest hat, and the room below it, which the crouch of a stalk needs more of than sitting does.
export const CAT_BOX = { width: 400, above: 240, below: 290 };

export const toScreen = ({ x, y }: Point, area: { width: number; height: number }): Point =>
  ({ x: (x * SCREEN.width) / area.width, y: (y * SCREEN.height) / area.height });

export const toArea = ({ x, y }: Point, area: { width: number; height: number }): Point =>
  ({ x: (x * area.width) / SCREEN.width, y: (y * area.height) / SCREEN.height });

const clamp = (value: number, low: number, high: number) => Math.max(low, Math.min(high, value));

// Where the middle of the cat may be, so that all of it stays in the window.
export const BOUNDS = {
  minX: CAT_BOX.width / 2,
  maxX: SCREEN.width - CAT_BOX.width / 2,
  minY: CAT_BOX.above,
  maxY: SCREEN.height - CAT_BOX.below,
};

export const clampCat = ({ x, y }: Point): Point =>
  ({ x: clamp(x, BOUNDS.minX, BOUNDS.maxX), y: clamp(y, BOUNDS.minY, BOUNDS.maxY) });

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
  board: TeaserWandBlackboard, wand: Point, before: Point, cat: Point, dt: number, lastFacing: -1 | 1,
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
  const referenceSpeed = Math.max(900, Math.hypot(SCREEN.width, SCREEN.height) * 0.65);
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
