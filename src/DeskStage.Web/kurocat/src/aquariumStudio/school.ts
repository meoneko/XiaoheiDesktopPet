import * as T from 'three';
import {
  TANK_SPECIES,
  type AquariumDockSide,
  type TankSpeciesId as AquariumSpeciesId,
  type AquariumSpeciesSpec,
} from '../aquariumTypes';
import { ATLANTIS_COLLIDER, ATLANTIS_PORTALS } from './atlantisCastle';
import { buildRibbon } from './ribbon';
import { buildStars } from './stars';
import { buildReef } from './reef';
import { D, floorHeight, H, SURFACE, TAU, W } from './water';
import type { makeShadows } from './garden';

type Layout = [x: number, y: number, z: number, size: number, roam: number];
type Route = {
  id: AquariumSpeciesId;
  basic?: Layout;
  all: Layout;
  right?: boolean;
  pace: number;
  zRadius: number;
  yWander: number;
  wanderRate: number;
};

// Full-tank 3D roaming territories: high cruisers soar above the castle into the top-left corner,
// mid/low cruisers & bottom walkers explore the wide open center, far-right, and golden crown corners,
// and generous Z depth orbits use the full 3.38-deep tank!
const routes: Route[] = [
  {
    id: 'oarfish',
    basic: [-0.30, 1.62, -0.22, 3.05, 2.70],
    all: [-0.30, 1.66, -0.32, 2.88, 2.85],
    pace: 0.11,
    zRadius: 0.78,
    yWander: 0.32,
    wanderRate: 0.14,
  },
  {
    id: 'arowana',
    basic: [0.30, 1.50, 0.16, 2.5, 2.90],
    all: [0.35, 1.56, 0.24, 2.22, 3.05],
    pace: 0.14,
    zRadius: 0.86,
    yWander: 0.36,
    wanderRate: 0.17,
  },
  {
    id: 'narwhal',
    basic: [-0.15, 1.28, -0.32, 2.08, 2.85],
    all: [-0.10, 1.32, -0.40, 1.82, 3.00],
    pace: 0.15,
    zRadius: 0.86,
    yWander: 0.34,
    wanderRate: 0.15,
  },
  {
    id: 'manta',
    basic: [1.15, 0.26, 0.12, 2.02, 2.15],
    all: [1.25, 0.22, -0.10, 1.66, 2.20],
    pace: 0.13,
    zRadius: 0.78,
    yWander: 0.54,
    wanderRate: 0.14,
  },
  {
    id: 'turtle',
    basic: [1.35, 0.06, 0.16, 1.56, 2.05],
    all: [1.45, 0.08, 0.20, 1.26, 2.15],
    pace: 0.13,
    zRadius: 0.94,
    yWander: 0.52,
    wanderRate: 0.16,
  },
  {
    id: 'puffer',
    basic: [1.25, -0.48, 0.40, 1.38, 2.15],
    all: [1.25, -0.52, 0.44, 1.12, 2.25],
    pace: 0.16,
    zRadius: 0.92,
    yWander: 0.54,
    wanderRate: 0.20,
  },
  {
    id: 'angler',
    basic: [1.30, -1.02, 0.34, 1.56, 2.10],
    all: [1.35, -1.06, 0.36, 1.28, 2.20],
    right: true,
    pace: 0.15,
    zRadius: 0.96,
    yWander: 0.46,
    wanderRate: 0.17,
  },
  {
    id: 'crab',
    basic: [1.40, 0, 0.52, 1.5, 1.85],
    all: [1.45, 0, 0.52, 1.24, 1.90],
    pace: 0.19,
    zRadius: 0.42,
    yWander: 0,
    wanderRate: 0,
  },
  {
    id: 'koi',
    all: [-0.15, 1.38, -0.38, 1.52, 3.15],
    right: true,
    pace: 0.17,
    zRadius: 0.92,
    yWander: 0.36,
    wanderRate: 0.19,
  },
  {
    id: 'salmon',
    all: [1.35, -0.82, -0.42, 1.48, 2.25],
    right: true,
    pace: 0.19,
    zRadius: 0.94,
    yWander: 0.54,
    wanderRate: 0.19,
  },
  {
    id: 'lobster',
    all: [1.45, 0, -0.48, 1.44, 1.95],
    pace: 0.14,
    zRadius: 0.44,
    yWander: 0,
    wanderRate: 0,
  },
  {
    id: 'octopus',
    all: [1.45, -1.16, -0.24, 0.94, 2.20],
    pace: 0.17,
    zRadius: 1.02,
    yWander: 0.50,
    wanderRate: 0.18,
  },
];

type Vec3 = [number, number, number];
type VisitPhase = 'none' | 'to_gate' | 'entering' | 'inside' | 'exiting' | 'returning';

export interface SchoolAnimal {
  root: T.Group;
  spec: AquariumSpeciesSpec;
  hasBasicLayout: boolean;
  tag: HTMLSpanElement;
  setPresent(value: boolean): void;
  splash(side: AquariumDockSide): void;
  poke(): void;
  step(dt: number, full: boolean, night: number): void;
  lift: number;
  labelPos?: T.Vector3;
  labelSize?: number;
}

interface PeerState {
  id: AquariumSpeciesId;
  active: boolean;
  x: number;
  y: number;
  z: number;
  rx: number;
  ry: number;
  rz: number;
  isBottom: boolean;
  isFloater: boolean;
  inCastle: boolean;
  bondedIdx: number;
  bondedClose: boolean;
}

const TALL_SPECIES = new Set<AquariumSpeciesId>([
  'sunfish',
  'twin_jellyfish',
  'crab',
  'duplex_hermit_crab',
  'octopus',
  'puffer',
  'angler',
  'kissing_gourami',
  'twin_seadragon',
]);

const SLIM_SPECIES = new Set<AquariumSpeciesId>([
  'oarfish',
  'arowana',
  'salmon',
  'twin_electric_eel',
  'manta',
  'lobster',
]);

const WIDE_SPECIES = new Set<AquariumSpeciesId>([
  'manta',
  'turtle',
  'puffer',
  'angler',
  'crab',
  'lobster',
  'octopus',
  'twin_jellyfish',
  'sushi_boat',
  'duplex_hermit_crab',
  'starlight_whale',
  'yin_yang_koi',
]);

function getSpeciesRadii(id: AquariumSpeciesId, effectiveWidth: number): [number, number, number] {
  const rx = effectiveWidth * 0.44;
  const ry =
    effectiveWidth *
    (id === 'oarfish'
      ? 0.13
      : id === 'narwhal'
        ? 0.20
        : TALL_SPECIES.has(id)
          ? 0.35
          : SLIM_SPECIES.has(id)
            ? 0.18
            : 0.24);
  const rz = effectiveWidth * (id === 'oarfish' ? 0.14 : WIDE_SPECIES.has(id) ? 0.28 : 0.20);
  return [rx, ry, rz];
}

// 15 of 21 species can enter & exit the enlarged 1.48x Atlantis Castle at nearly full natural size!
const SAND_CASTLE_VISITORS = new Set<AquariumSpeciesId>(['duplex_hermit_crab', 'crab', 'lobster']);
const SWIM_CASTLE_VISITORS = new Set<AquariumSpeciesId>([
  'koi',
  'salmon',
  'puffer',
  'angler',
  'kissing_gourami',
  'yin_yang_koi',
  'twin_electric_eel',
  'octopus',
  'turtle',
  'sunfish',
  'twin_seadragon',
  'narwhal',
]);

// Deterministic initial castle visit delays so a crab AND a fish visit within ~4-6s,
// followed by staggered natural visits across all 15 eligible species.
const INITIAL_VISIT_COOLDOWN: Partial<Record<AquariumSpeciesId, number>> = {
  duplex_hermit_crab: 4.2,
  koi: 5.8,
  turtle: 9.5,
  crab: 11.2,
  puffer: 12.6,
  sunfish: 14.4,
  salmon: 16.2,
  twin_seadragon: 17.8,
  lobster: 18.6,
  yin_yang_koi: 19.4,
  angler: 21.0,
  narwhal: 22.6,
  kissing_gourami: 24.2,
  octopus: 25.8,
  twin_electric_eel: 27.4,
};

const CASTLE_CENTER_X = ATLANTIS_COLLIDER.x;
const CASTLE_CENTER_Z = ATLANTIS_COLLIDER.z;

const SAND_APPROACH: Vec3 = [ATLANTIS_PORTALS.sandApproach[0], 0, ATLANTIS_PORTALS.sandApproach[1]];
const SAND_INSIDE: Vec3 = [ATLANTIS_PORTALS.sandInside[0], 0, ATLANTIS_PORTALS.sandInside[1]];
const SWIM_APPROACH: Vec3 = [
  ATLANTIS_PORTALS.swimApproachRight[0],
  ATLANTIS_PORTALS.swimApproachRight[1],
  ATLANTIS_PORTALS.swimApproachRight[2],
];
const SWIM_INSIDE: Vec3 = [
  ATLANTIS_PORTALS.swimInside[0],
  ATLANTIS_PORTALS.swimInside[1],
  ATLANTIS_PORTALS.swimInside[2],
];
const SWIM_EXIT: Vec3 = [
  ATLANTIS_PORTALS.swimExitFront[0],
  ATLANTIS_PORTALS.swimExitFront[1],
  ATLANTIS_PORTALS.swimExitFront[2],
];

const SEP_TRIGGER = 1.18;
const SEP_RELEASE = 1.48;

function vecLen3(a: Vec3, b: Vec3): number {
  return Math.hypot(b[0] - a[0], b[1] - a[1], b[2] - a[2]);
}

function unitDir3(from: Vec3, to: Vec3): Vec3 {
  const dx = to[0] - from[0];
  const dy = to[1] - from[1];
  const dz = to[2] - from[2];
  const len = Math.hypot(dx, dy, dz);
  return len > 1e-5 ? [dx / len, dy / len, dz / len] : [-1, 0, 0];
}

function scaleVec3(v: Vec3, s: number): Vec3 {
  return [v[0] * s, v[1] * s, v[2] * s];
}

function evalHermite3(p0: Vec3, m0: Vec3, p1: Vec3, m1: Vec3, u: number): Vec3 {
  const t = T.MathUtils.clamp(u, 0, 1);
  const t2 = t * t;
  const t3 = t2 * t;
  const h00 = 2 * t3 - 3 * t2 + 1;
  const h10 = t3 - 2 * t2 + t;
  const h01 = -2 * t3 + 3 * t2;
  const h11 = t3 - t2;
  return [
    h00 * p0[0] + h10 * m0[0] + h01 * p1[0] + h11 * m1[0],
    h00 * p0[1] + h10 * m0[1] + h01 * p1[1] + h11 * m1[1],
    h00 * p0[2] + h10 * m0[2] + h01 * p1[2] + h11 * m1[2],
  ];
}

function shortestAngleDiff(from: number, to: number): number {
  let d = (to - from) % TAU;
  if (d > Math.PI) d -= TAU;
  if (d < -Math.PI) d += TAU;
  return d;
}

function dampAngle(current: number, target: number, lambda: number, dt: number): number {
  if (dt <= 0) return current;
  return current + shortestAngleDiff(current, target) * (1 - Math.exp(-lambda * dt));
}

const SAND_IN_DIR = unitDir3(SAND_APPROACH, SAND_INSIDE);
const SAND_OUT_DIR = scaleVec3(SAND_IN_DIR, -1);
const SWIM_IN_DIR = unitDir3(SWIM_APPROACH, SWIM_INSIDE);
const SWIM_OUT_DIR = unitDir3(SWIM_INSIDE, SWIM_EXIT);
const SWIM_RETURN_BIAS_DIR = unitDir3(
  [0, 0, 0],
  [SWIM_OUT_DIR[0] + 0.46, SWIM_OUT_DIR[1] + 0.12, SWIM_OUT_DIR[2] * 0.52],
);
const SWIM_ENTRY_YAW = Math.atan2(SWIM_IN_DIR[2], -SWIM_IN_DIR[0]);
const SWIM_EXIT_YAW = Math.atan2(SWIM_OUT_DIR[2], -SWIM_OUT_DIR[0]);
const SWIM_ENTRY_YAW_POSX = Math.atan2(-SWIM_IN_DIR[2], SWIM_IN_DIR[0]);
const SWIM_EXIT_YAW_POSX = Math.atan2(-SWIM_OUT_DIR[2], SWIM_OUT_DIR[0]);
const SAND_ENTRY_YAW = Math.atan2(SAND_IN_DIR[2], -SAND_IN_DIR[0]);
const SAND_EXIT_YAW = Math.atan2(SAND_OUT_DIR[2], -SAND_OUT_DIR[0]);

function createAnimal(id: AquariumSpeciesId, locale: () => string) {
  switch (id) {
    case 'angler':
    case 'manta':
    case 'puffer':
      return buildStars(id);
    case 'crab':
    case 'turtle':
    case 'lobster':
    case 'octopus':
      return buildReef(id, locale);
    default:
      return buildRibbon(id);
  }
}

// As in the 2D tank, a tank docked to the cat's right receives fish from the left.
export const SPLASH_DELAY = 0.24;
export const splashX = (dockSide: AquariumDockSide) => (dockSide === 'right' ? -2.55 : 2.55);
const SETTLE_TIME = 0.78;

export function buildSchool(
  scene: T.Scene,
  makeShadow: ReturnType<typeof makeShadows>,
  labels: HTMLElement = document.getElementById('labels')!,
  locale: () => string = () => 'vi',
) {
  // Two shared occupant slots so bottom walkers & swimmers never pile up inside the Atlantis Castle.
  let activeSandVisitor: AquariumSpeciesId | null = null;
  let activeSwimVisitor: AquariumSpeciesId | null = null;
  // Track completed visit counts per active visitor for fair round-robin turns across all 15 species
  const visitCounts = new Map<AquariumSpeciesId, number>();

  // Shared live 3D bounding-ellipsoid state for all 21 species (23 live bodies: 19 single + 2 split pairs).
  const peerStates: PeerState[] = [];
  const routePeerIndices: Array<[number, number]> = routes.map(({ id }) => {
    const makePeer = (bondedIdx = -1): PeerState => ({
      id,
      active: false,
      x: 0,
      y: 0,
      z: 0,
      rx: 0.4,
      ry: 0.25,
      rz: 0.2,
      isBottom: id === 'crab' || id === 'lobster' || id === 'duplex_hermit_crab',
      isFloater: id === 'sushi_boat',
      inCastle: false,
      bondedIdx,
      bondedClose: false,
    });
    const idxA = peerStates.length;
    peerStates.push(makePeer());
    return [idxA, -1];
  });

  // Staggered initial orbit angles spread across left/right corners & front/back depth while avoiding head-on starts.
  const orbitSeeds = [
    0.85, -0.78, 2.32, 0.34, -2.18, 1.04, -0.42, 0.62, 2.74, -1.08, -2.54, 0.96, 3.52, -0.58, 2.12, 0.44, -0.92,
    2.58, -2.26, 3.84, 1.12,
  ];

  const animals: SchoolAnimal[] = routes.map(({ id, basic, all, pace, right, zRadius, yWander, wanderRate }, idx) => {
    const spec = TANK_SPECIES[id];
    const [selfPeerIdx, partnerPeerIdx] = routePeerIndices[idx];

    const animal = createAnimal(id, locale);
    const root = animal.root;
    scene.add(root);
    root.name = id;
    const shadow = makeShadow(0, 0, 0, 1, 1, 0.2);
    const tag = document.createElement('span');
    tag.textContent = spec.name;
    tag.hidden = true;
    labels.append(tag);
    const isBottom = id === 'crab' || id === 'lobster' || id === 'duplex_hermit_crab';
    const isCrabWalker = id === 'crab' || id === 'duplex_hermit_crab';
    const isJelly = id === 'twin_jellyfish';
    const isFloater = id === 'sushi_boat';
    const isFrontSwimmer = id === 'octopus';
    const isDirectionalSwimmer =
      !isBottom && !isFloater && !isJelly && !isFrontSwimmer && id !== 'manta';
    const isOverDomeCruiser =
      id === 'oarfish' || id === 'arowana' || id === 'narwhal' || id === 'koi' || id === 'yin_yang_koi';
    const isSandVisitor = SAND_CASTLE_VISITORS.has(id);
    const isSwimVisitor = SWIM_CASTLE_VISITORS.has(id);
    const dir = right ? 1 : -1;
    let phase = (idx * 1.23) % TAU;
    let bob = (idx * 2.42) % TAU;
    let orbit = ((orbitSeeds[idx % orbitSeeds.length] % TAU) + TAU) % TAU;
    let wander = (idx * 1.73) % TAU;
    let pulse = 0;
    let present = true;
    let entry: { time: number; x: number; rotation: T.Quaternion } | undefined;

    // Distance-coupled locomotion & smooth heading state
    let prevX = 0;
    let prevY = 0;
    let prevZ = 0;
    let hasPrev = false;
    let walkPhase = 0;
    let smoothMoveAmt = 0;
    let lastMoveDir = dir;
    let currentYaw = 0;
    let hasYaw = false;
    let smoothPitch = 0;
    let lastFullMode: boolean | null = null;

    // Smoothly damped 3D peer-separation offsets
    let sepX = 0;
    let sepY = 0;
    let sepZ = 0;

    // Atlantis Castle occasional visit state machine
    let visitPhase: VisitPhase = 'none';
    let visitT = 0;
    let visitDur = 1;
    let visitCount = 0;
    let visitCooldown = INITIAL_VISIT_COOLDOWN[id] ?? 24;
    let segP0: Vec3 = [0, 0, 0];
    let segM0: Vec3 = [0, 0, 0];
    let segP1: Vec3 = [0, 0, 0];
    let segM1: Vec3 = [0, 0, 0];
    let castleDuck = 0;

    const releaseCastleSlot = () => {
      if (activeSandVisitor === id) activeSandVisitor = null;
      if (activeSwimVisitor === id) activeSwimVisitor = null;
    };

    const cancelVisit = (minCooldown = 0) => {
      if (visitPhase !== 'none') {
        visitPhase = 'none';
        visitT = 0;
        castleDuck = 0;
      }
      releaseCastleSlot();
      if (minCooldown > 0) {
        visitCooldown = Math.max(visitCooldown, minCooldown);
      }
    };

    const hide = () => {
      root.visible = shadow.visible = false;
      if (!tag.hidden) tag.hidden = true;
      peerStates[selfPeerIdx].active = false;
      peerStates[selfPeerIdx].inCastle = false;
    };

    const computePatrol = (layout: Layout, touch: number) => {
      const [cx, cy, cz, width, a] = layout;
      const [, patRy, patRz] = getSpeciesRadii(id, width);
      let px: number;
      let pz: number;
      let patMoveAmt = 1;
      let patMoveDir = Math.cos(orbit) * dir >= 0 ? 1 : -1;

      if (isCrabWalker) {
        // Quintic smootherstep sand patrol with wide front/back depth sweep across the seabed.
        const u = Math.sin(orbit);
        const u2 = u * u;
        const eased = u * (1.875 - 1.25 * u2 + 0.375 * u2 * u2);
        const deriv = Math.cos(orbit) * (1.875 - 3.75 * u2 + 1.875 * u2 * u2);
        patMoveAmt = Math.min(1, Math.abs(deriv) / 1.05);
        patMoveDir = deriv * dir >= 0 ? 1 : -1;
        px = cx + dir * a * eased;
        pz = cz + dir * zRadius * Math.cos(orbit);
      } else if (isFloater) {
        px = cx + dir * a * Math.sin(orbit);
        pz = cz + dir * zRadius * Math.cos(orbit);
      } else if (isJelly) {
        px = cx + dir * a * Math.sin(orbit) + 0.05 * Math.sin(bob);
        pz = cz + dir * zRadius * Math.cos(orbit);
      } else {
        px = cx + dir * a * Math.sin(orbit);
        pz = cz + dir * zRadius * Math.cos(orbit);
      }

      // Generous corner-to-corner glass margins across X and Z
      const glassLimitX = Math.max(1.4, W * 0.5 - 0.30 - width * 0.36);
      const glassLimitZ = Math.max(0.45, D * 0.5 - 0.30 - patRz);
      px = T.MathUtils.clamp(px, -glassLimitX, glassLimitX);
      pz = T.MathUtils.clamp(pz, -glassLimitZ, glassLimitZ);

      const bed = floorHeight(px, pz);
      // Strictly integer harmonics on wrapped wander phase (ZERO wrap-snapping!)
      const wanderY = yWander > 0 ? yWander * (0.76 * Math.sin(wander) + 0.24 * Math.cos(wander * 2)) : 0;

      let py = isBottom
        ? bed +
          width * (id === 'crab' ? 0.45 : id === 'duplex_hermit_crab' ? 0.34 : 0.18) +
          touch * (isCrabWalker ? 0.22 : 0.17)
        : isFloater
          ? SURFACE + 0.018 + 0.032 * Math.sin(bob) + touch * 0.14
          : isJelly
            ? cy + wanderY + 0.14 * Math.sin(bob * 2 - 0.85) + 0.05 * Math.sin(orbit) + touch * 0.12
            : cy + wanderY + 0.09 * Math.sin(bob) + 0.061 * Math.sin(orbit * 2) + touch * 0.086;

      if (!isBottom && !isFloater) {
        const minPatrolY = bed + patRy + 0.18;
        const maxPatrolY = SURFACE - 0.18 - patRy;
        py = T.MathUtils.clamp(py, minPatrolY, Math.max(minPatrolY, maxPatrolY));
      }

      // Standard patrol heading yaw
      let pyaw = Math.atan2(-dir * zRadius * Math.sin(orbit), -dir * a * Math.cos(orbit));
      if (isCrabWalker) {
        pyaw = 0.06 + 0.14 * lastMoveDir * smoothMoveAmt;
      } else if (isFloater) {
        pyaw = 0.12 + 0.18 * Math.sin(orbit);
      } else if (isJelly) {
        pyaw = 0.08 * Math.sin(orbit);
      } else if (isFrontSwimmer) {
        pyaw = 0.14 + 0.22 * Math.sin(orbit);
      }
      if (id === 'lobster') pyaw = 0.21 * Math.sin(orbit);
      if (id === 'manta') pyaw = 0.98 + 0.12 * Math.sin(orbit);
      if (id === 'puffer' || id === 'angler') pyaw += 0.61 * -dir * Math.cos(orbit);
      if (id === 'narwhal' || id === 'turtle') pyaw += 0.35 * Math.cos(orbit);

      return { px, py, pz, pyaw, patMoveAmt, patMoveDir };
    };

    const startSandVisit = (curX: number, curZ: number) => {
      activeSandVisitor = id;
      const walkSpeed = id === 'lobster' ? 0.52 : 0.58;
      segP0 = [curX, 0, curZ];
      segP1 = SAND_APPROACH;
      const segLen = vecLen3(segP0, segP1);
      visitDur = Math.max(0.65, segLen / walkSpeed);
      segM0 = [0, 0, 0];
      segM1 = scaleVec3(SAND_IN_DIR, Math.min(walkSpeed * visitDur, segLen * 1.05));
      sepX = sepY = sepZ = 0;
      visitPhase = 'to_gate';
      visitT = 0;
    };

    const startSwimVisit = (curX: number, curY: number, curZ: number, curDx: number, curDy: number, curDz: number) => {
      activeSwimVisitor = id;
      const swimSpeed = 0.96;
      segP0 = [curX, curY, curZ];
      segP1 = SWIM_APPROACH;
      const segLen = vecLen3(segP0, segP1);
      visitDur = Math.max(0.75, segLen / swimSpeed);
      const curSpd = Math.hypot(curDx, curDy, curDz);
      if (curSpd > 1e-4) {
        const m0Scale = Math.min(0.55 * segLen, swimSpeed * visitDur * 0.6);
        segM0 = [(curDx / curSpd) * m0Scale, (curDy / curSpd) * m0Scale, (curDz / curSpd) * m0Scale];
      } else {
        segM0 = [0, 0, 0];
      }
      segM1 = scaleVec3(SWIM_IN_DIR, Math.min(swimSpeed * visitDur, segLen * 1.05));
      sepX = sepY = sepZ = 0;
      visitPhase = 'to_gate';
      visitT = 0;
    };

    return {
      root,
      spec,
      hasBasicLayout: !!basic,
      tag,
      setPresent(value: boolean) {
        present = value;
        if (!present) {
          cancelVisit();
          hide();
          entry = undefined;
          pulse = 0;
          hasPrev = false;
          hasYaw = false;
          smoothMoveAmt = 0;
          smoothPitch = 0;
          sepX = sepY = sepZ = 0;
        }
      },
      splash(side: AquariumDockSide) {
        cancelVisit(8.5);
        const x = splashX(side);
        const front =
          id === 'crab' || id === 'octopus' || id === 'duplex_hermit_crab' || id === 'sushi_boat';
        const yaw = front ? 0 : x < 0 ? Math.PI - 0.32 : 0.32;
        const rotation = new T.Quaternion().setFromEuler(new T.Euler(0, yaw, front ? 0 : 0.43, 'YZX'));
        entry = { time: 0, x, rotation };
        hasPrev = false;
        sepX = sepY = sepZ = 0;
        peerStates[selfPeerIdx].active = false;
      },
      poke() {
        pulse = 1;
      },
      step(dt: number, full: boolean, night: number) {
        const layout = present && (full ? all : basic);
        if (!layout) {
          cancelVisit();
          hide();
          hasPrev = false;
          hasYaw = false;
          smoothMoveAmt = 0;
          smoothPitch = 0;
          sepX = sepY = sepZ = 0;
          return;
        }
        if (lastFullMode !== null && lastFullMode !== full) {
          hasPrev = false;
          sepX = sepY = sepZ = 0;
        }
        lastFullMode = full;

        root.visible = shadow.visible = true;
        const [, , , width] = layout;
        const touch = Math.sin(Math.PI * pulse ** 2);
        pulse = Math.max(0, pulse - dt / 1.42);
        phase = (phase + dt * spec.waveFreq * (1 + touch * 0.63)) % TAU;
        bob = (bob + dt * (1.15 + pace * 1.6)) % TAU;
        // Pause patrol orbit & vertical wander during a castle visit so returning rejoins seamlessly.
        if (visitPhase === 'none') {
          orbit = (orbit + dt * pace * (1 + touch * 0.35)) % TAU;
          if (wanderRate > 0) {
            wander = (wander + dt * wanderRate) % TAU;
          }
        }

        const patrol = computePatrol(layout, touch);

        // Generous clearance fit for the enlarged 1.48x vaulted Atlantis chambers so visitors stay nearly full natural size
        const insideMaxWidth =
          id === 'crab'
            ? 1.24
            : id === 'duplex_hermit_crab'
              ? 1.32
              : id === 'lobster'
                ? 1.40
                : 1.56;
        const [patRx, patRy, patRz] = getSpeciesRadii(id, width);

        // C1-smooth singularity-free Atlantis Castle masonry avoidance:
        // - High over-dome cruisers glide smoothly over a continuous bell-curve roof into the top-left corner.
        // - All other non-floater species glide cleanly around the right-side circular perimeter.
        const avoidCastleAt = (
          cx0: number,
          cy0: number,
          cz0: number,
          cRx: number,
          cRy: number,
        ): [number, number, number] => {
          let ax = cx0;
          let ay = cy0;
          const az = cz0;
          const maxClear = SURFACE - 0.14 - cRy;
          const safeR = ATLANTIS_COLLIDER.bodyRadius + cRx * 0.72;
          const dxC = ax - CASTLE_CENTER_X;
          const dzC = az - CASTLE_CENTER_Z;
          const dist = Math.hypot(dxC, dzC);
          if (isOverDomeCruiser) {
            const roofClearY = Math.min(maxClear, ATLANTIS_COLLIDER.roofY + cRy * 0.72 + 0.04);
            const domeMask = T.MathUtils.smoothstep(safeR + 0.90 - dist, 0, 0.90);
            if (domeMask > 0) {
              const bedAt = floorHeight(ax, az);
              const minDomeY = T.MathUtils.lerp(bedAt + cRy + 0.10, roofClearY, domeMask);
              if (ay < minDomeY) ay = minDomeY;
            }
          } else if (Math.abs(dzC) < safeR) {
            const rightEdgeX = CASTLE_CENTER_X + Math.sqrt(Math.max(0, safeR * safeR - dzC * dzC));
            if (ax < rightEdgeX) ax = rightEdgeX;
          }
          return [ax, ay, az];
        };

        // Pre-cleared patrol target so returning from a castle visit lands seamlessly on the true post-avoidance route
        const patrolClear: Vec3 = !isFloater
          ? avoidCastleAt(patrol.px, patrol.py, patrol.pz, patRx, patRy)
          : [patrol.px, patrol.py, patrol.pz];
        const patMinX = -W * 0.5 + 0.24 + patRx * 0.65;
        const patMaxX = W * 0.5 - 0.24 - patRx * 0.65;
        const patMinZ = -D * 0.5 + 0.24 + patRz * 0.75;
        const patMaxZ = D * 0.5 - 0.24 - patRz * 0.75;
        patrolClear[0] = T.MathUtils.clamp(patrolClear[0], patMinX, patMaxX);
        patrolClear[2] = T.MathUtils.clamp(patrolClear[2], patMinZ, patMaxZ);

        // Trigger occasional visits inside the enlarged left Atlantis Castle when cooldown expires & slot is free
        if (visitPhase === 'none' && !entry && dt > 0 && (isSandVisitor || isSwimVisitor)) {
          visitCooldown -= dt;
          if (visitCooldown <= 0) {
            const curX = hasPrev ? prevX : patrolClear[0];
            const curY = hasPrev ? prevY : patrolClear[1];
            const curZ = hasPrev ? prevZ : patrolClear[2];
            if (isSandVisitor) {
              const clearSand =
                (patrolClear[0] > -1.05 || (patrolClear[2] > 0.72 && patrolClear[0] > -2.10)) &&
                (curX > -1.05 || (curZ > 0.72 && curX > -2.10));
              let minSandVisits = visitCount;
              for (const p of peerStates) {
                if (p.active && SAND_CASTLE_VISITORS.has(p.id)) {
                  minSandVisits = Math.min(minSandVisits, visitCounts.get(p.id) ?? 0);
                }
              }
              if (activeSandVisitor === null && clearSand && visitCount <= minSandVisits) {
                startSandVisit(curX, curZ);
              } else {
                visitCooldown = activeSandVisitor !== null ? 1.8 + ((idx * 1.13) % 2.2) : 0.75;
              }
            } else if (isSwimVisitor) {
              const clearSwim =
                (patrolClear[0] > -1.05 || (patrolClear[2] > 0.72 && patrolClear[0] > -2.05)) &&
                (curX > -1.05 || (curZ > 0.72 && curX > -2.05));
              let minSwimVisits = visitCount;
              for (const p of peerStates) {
                if (p.active && SWIM_CASTLE_VISITORS.has(p.id)) {
                  minSwimVisits = Math.min(minSwimVisits, visitCounts.get(p.id) ?? 0);
                }
              }
              if (activeSwimVisitor === null && clearSwim && visitCount <= minSwimVisits) {
                const vxEst = hasPrev ? patrolClear[0] - prevX : 0;
                const vyEst = hasPrev ? patrolClear[1] - prevY : 0;
                const vzEst = hasPrev ? patrolClear[2] - prevZ : 0;
                startSwimVisit(curX, curY, curZ, vxEst, vyEst, vzEst);
              } else {
                visitCooldown = activeSwimVisitor !== null ? 1.6 + ((idx * 1.29) % 2.4) : 0.75;
              }
            }
          }
        }

        let x = patrolClear[0];
        let y = patrolClear[1];
        let z = patrolClear[2];
        let visitPitch = 0;

        // Advance active Atlantis Castle visit state machine
        if (visitPhase !== 'none') {
          visitT += dt;
          const u = visitDur > 1e-4 ? Math.min(1, visitT / visitDur) : 1;

          if (isSandVisitor) {
            const walkSpeed = id === 'lobster' ? 0.52 : 0.58;
            if (visitPhase === 'to_gate') {
              const p = evalHermite3(segP0, segM0, segP1, segM1, u);
              x = p[0];
              z = p[2];
              castleDuck = 0;
              if (u >= 1) {
                segP0 = SAND_APPROACH;
                segP1 = SAND_INSIDE;
                const segLen = vecLen3(segP0, segP1);
                visitDur = Math.max(0.85, segLen / (walkSpeed * 0.92));
                segM0 = scaleVec3(SAND_IN_DIR, Math.min(walkSpeed * visitDur, segLen * 1.12));
                segM1 = [0, 0, 0];
                visitPhase = 'entering';
                visitT = 0;
              }
            } else if (visitPhase === 'entering') {
              const p = evalHermite3(segP0, segM0, segP1, segM1, u);
              x = p[0];
              z = p[2];
              castleDuck = T.MathUtils.smoothstep(u, 0.12, 0.72);
              if (u >= 1) {
                visitPhase = 'inside';
                visitT = 0;
                visitDur = 2.4 + ((visitCount * 0.73 + idx * 0.41) % 1.2);
                castleDuck = 1;
              }
            } else if (visitPhase === 'inside') {
              x = SAND_INSIDE[0];
              z = SAND_INSIDE[2];
              castleDuck = 1;
              if (u >= 1) {
                segP0 = SAND_INSIDE;
                segP1 = SAND_APPROACH;
                const segLen = vecLen3(segP0, segP1);
                visitDur = Math.max(0.85, segLen / (walkSpeed * 0.92));
                segM0 = [0, 0, 0];
                segM1 = scaleVec3(SAND_OUT_DIR, Math.min(walkSpeed * visitDur, segLen * 1.12));
                visitPhase = 'exiting';
                visitT = 0;
              }
            } else if (visitPhase === 'exiting') {
              const p = evalHermite3(segP0, segM0, segP1, segM1, u);
              x = p[0];
              z = p[2];
              castleDuck = 1 - T.MathUtils.smoothstep(u, 0.25, 0.85);
              if (u >= 1) {
                segP0 = SAND_APPROACH;
                segP1 = [patrolClear[0], 0, patrolClear[2]];
                const segLen = vecLen3(segP0, segP1);
                visitDur = Math.max(0.65, segLen / walkSpeed);
                segM0 = scaleVec3(SAND_OUT_DIR, Math.min(walkSpeed * visitDur, segLen * 1.05));
                segM1 = [0, 0, 0];
                visitPhase = 'returning';
                visitT = 0;
                castleDuck = 0;
              }
            } else if (visitPhase === 'returning') {
              const liveTarget: Vec3 = [patrolClear[0], 0, patrolClear[2]];
              const p = evalHermite3(segP0, segM0, liveTarget, segM1, u);
              x = p[0];
              z = p[2];
              castleDuck = 0;
              if (u >= 1) {
                visitPhase = 'none';
                visitT = 0;
                visitCount += 1;
                visitCounts.set(id, visitCount);
                releaseCastleSlot();
                visitCooldown = 14 + ((visitCount * 7.3 + idx * 3.1) % 14);
              }
            }
          } else {
            const swimSpeed = 0.96;
            if (visitPhase === 'to_gate') {
              const p = evalHermite3(segP0, segM0, segP1, segM1, u);
              x = p[0];
              y = p[1];
              z = p[2];
              castleDuck = 0;
              if (u >= 1) {
                segP0 = SWIM_APPROACH;
                segP1 = SWIM_INSIDE;
                const segLen = vecLen3(segP0, segP1);
                visitDur = Math.max(0.9, segLen / (swimSpeed * 0.92));
                segM0 = scaleVec3(SWIM_IN_DIR, Math.min(swimSpeed * visitDur, segLen * 1.1));
                segM1 = scaleVec3(SWIM_IN_DIR, 0.18 * segLen);
                visitPhase = 'entering';
                visitT = 0;
              }
            } else if (visitPhase === 'entering') {
              const p = evalHermite3(segP0, segM0, segP1, segM1, u);
              x = p[0];
              y = p[1];
              z = p[2];
              castleDuck = T.MathUtils.smoothstep(u, 0.18, 0.8);
              if (u >= 1) {
                visitPhase = 'inside';
                visitT = 0;
                visitDur = 2.0 + ((visitCount * 0.67 + idx * 0.39) % 1.2);
                castleDuck = 1;
              }
            } else if (visitPhase === 'inside') {
              // Gentle dreamy hover inside the glowing crystal sanctuary (integer harmonics on bob, zero snap at u=0/1!)
              const driftEnv = Math.sin(Math.PI * u);
              x = SWIM_INSIDE[0] + 0.08 * Math.sin(bob) * driftEnv;
              y = SWIM_INSIDE[1] + 0.05 * Math.sin(bob * 2) * driftEnv;
              z = SWIM_INSIDE[2] + 0.06 * Math.cos(bob) * driftEnv;
              castleDuck = 1;
              if (u >= 1) {
                segP0 = SWIM_INSIDE;
                segP1 = SWIM_EXIT;
                const segLen = vecLen3(segP0, segP1);
                visitDur = Math.max(0.85, segLen / (swimSpeed * 0.92));
                segM0 = scaleVec3(SWIM_OUT_DIR, 0.24 * segLen);
                segM1 = scaleVec3(SWIM_OUT_DIR, Math.min(swimSpeed * visitDur, segLen * 1.1));
                visitPhase = 'exiting';
                visitT = 0;
              }
            } else if (visitPhase === 'exiting') {
              const p = evalHermite3(segP0, segM0, segP1, segM1, u);
              x = p[0];
              y = p[1];
              z = p[2];
              castleDuck = 1 - T.MathUtils.smoothstep(u, 0.2, 0.82);
              if (u >= 1) {
                segP0 = SWIM_EXIT;
                segP1 = [patrolClear[0], patrolClear[1], patrolClear[2]];
                const segLen = vecLen3(segP0, segP1);
                visitDur = Math.max(0.85, segLen / swimSpeed);
                segM0 = scaleVec3(SWIM_RETURN_BIAS_DIR, Math.min(swimSpeed * visitDur * 0.82, segLen * 0.9));
                segM1 = [0, 0, 0];
                visitPhase = 'returning';
                visitT = 0;
                castleDuck = 0;
              }
            } else if (visitPhase === 'returning') {
              const liveTarget: Vec3 = [patrolClear[0], patrolClear[1], patrolClear[2]];
              const p = evalHermite3(segP0, segM0, liveTarget, segM1, u);
              x = p[0];
              y = p[1];
              z = p[2];
              castleDuck = 0;
              if (u >= 1) {
                visitPhase = 'none';
                visitT = 0;
                visitCount += 1;
                visitCounts.set(id, visitCount);
                releaseCastleSlot();
                visitCooldown = 14 + ((visitCount * 7.3 + idx * 3.1) % 14);
              }
            }
          }
        }

        const effectiveWidth = T.MathUtils.lerp(width, Math.min(width, insideMaxWidth), castleDuck);
        const [rx, ry, rz] = getSpeciesRadii(id, effectiveWidth);

        if (isBottom) {
          const hopDamp = 1 - 0.55 * castleDuck;
          y =
            floorHeight(x, z) +
            effectiveWidth * (id === 'crab' ? 0.45 : id === 'duplex_hermit_crab' ? 0.34 : 0.18) +
            touch * hopDamp * (isCrabWalker ? 0.22 : 0.17);
        } else if (visitPhase !== 'none') {
          y += touch * (1 - 0.5 * castleDuck) * 0.086;
        }

        // Strict glass wall margins
        const minX = -W * 0.5 + 0.24 + rx * 0.65;
        const maxX = W * 0.5 - 0.24 - rx * 0.65;
        const minZ = -D * 0.5 + 0.24 + rz * 0.75;
        const maxZ = D * 0.5 - 0.24 - rz * 0.75;
        const maxClearY = SURFACE - 0.14 - ry;

        // ─── True 3D Anti-Clipping Peer Separation Engine ───────────────────────────
        const inCastle = visitPhase === 'entering' || visitPhase === 'inside' || visitPhase === 'exiting';
        // Smoothly tighten doorway alignment during final half of to_gate so visitors enter archways dead-center
        const gateAlign =
          visitPhase === 'to_gate'
            ? T.MathUtils.smoothstep(visitDur > 1e-4 ? visitT / visitDur : 1, 0.45, 0.96)
            : inCastle
              ? 1
              : 0;
        const baseX = x;
        const baseY = y;
        const baseZ = z;

        if (!entry) {
          const probeX = baseX + sepX;
          const probeY = isBottom || isFloater ? baseY : baseY + sepY;
          const probeZ = baseZ + sepZ;
          let addSepX = 0;
          let addSepY = 0;
          let addSepZ = 0;
          let nearestD = Infinity;

          for (let j = 0; j < peerStates.length; j++) {
            if (j === selfPeerIdx) continue;
            const p = peerStates[j];
            if (!p.active) continue;

            const sumRx = rx + p.rx;
            const sumRy = ry + p.ry;
            const sumRz = rz + p.rz;
            const dxP = probeX - p.x;
            const dyP = probeY - p.y;
            const dzP = probeZ - p.z;
            const nx = dxP / sumRx;
            const ny = isBottom && p.isBottom ? 0 : dyP / sumRy;
            const nz = dzP / sumRz;
            const d = Math.hypot(nx, ny, nz);
            if (d < nearestD) nearestD = d;

            if (d < SEP_TRIGGER) {
              let ux: number;
              let uy: number;
              let uz: number;
              if (d > 1e-3) {
                ux = nx / d;
                uy = ny / d;
                uz = nz / d;
              } else {
                const sign = selfPeerIdx > j ? 1 : -1;
                ux = sign * 0.25;
                uy = isBottom || isFloater ? 0 : sign * 0.45;
                uz = sign * 0.85;
                const uLen = Math.hypot(ux, uy, uz) || 1;
                ux /= uLen;
                uy /= uLen;
                uz /= uLen;
              }

              // Favor Z depth (1.35x) & Y altitude (1.15x) over X (0.75x) so passing fish glide cleanly around each other
              let wx = ux * 0.75;
              let wy = isBottom || isFloater ? 0 : uy * 1.15;
              let wz = uz * 1.35;
              if (isBottom && p.isBottom && Math.hypot(wx, wz) < 0.2) {
                wz = selfPeerIdx > j ? 1 : -1;
              }
              const wLen = Math.hypot(wx, wy, wz);
              if (wLen > 1e-4) {
                wx /= wLen;
                wy /= wLen;
                wz /= wLen;
              }

              const gap = SEP_TRIGGER - d;
              const baseWeight = isBottom && !p.isBottom ? 0.3 : 1.0;
              // Outside peers politely yield extra room to a creature entering/exiting the castle archway
              const visitorYield = !inCastle && p.inCastle ? 1.65 : 1.0;
              const push = (gap * 0.92 + gap * gap * 2.0) * baseWeight * visitorYield;
              addSepX += wx * sumRx * push;
              addSepY += wy * sumRy * push;
              addSepZ += wz * sumRz * push;
            }
          }

          const castleYield = T.MathUtils.lerp(1.0, 0.15, gateAlign);
          const hold = (1 - T.MathUtils.smoothstep(nearestD, SEP_TRIGGER, SEP_RELEASE)) * T.MathUtils.lerp(1.0, 0.2, gateAlign);
          let targetSepX = sepX * hold + addSepX * castleYield;
          let targetSepY = isBottom || isFloater ? 0 : sepY * hold + addSepY * castleYield;
          let targetSepZ = sepZ * hold + addSepZ * castleYield;

          const maxSep = T.MathUtils.lerp(1.48, 0.18, gateAlign);
          const tLen = Math.hypot(targetSepX, targetSepY, targetSepZ);
          if (tLen > maxSep) {
            const s = maxSep / tLen;
            targetSepX *= s;
            targetSepY *= s;
            targetSepZ *= s;
          }

          const dampRate = nearestD < 1.02 ? 8.8 : nearestD < SEP_TRIGGER ? 6.8 : 3.0;
          let nextSepX = T.MathUtils.damp(sepX, targetSepX, dampRate, dt);
          let nextSepY = isBottom || isFloater ? 0 : T.MathUtils.damp(sepY, targetSepY, dampRate, dt);
          let nextSepZ = T.MathUtils.damp(sepZ, targetSepZ, dampRate, dt);

          // Cap per-frame separation slew rate so dodges always glide like silk (zero jerks/spikes!)
          if (dt > 0) {
            const dSx = nextSepX - sepX;
            const dSy = nextSepY - sepY;
            const dSz = nextSepZ - sepZ;
            const dSLen = Math.hypot(dSx, dSy, dSz);
            const maxStep = 3.6 * dt;
            if (dSLen > maxStep) {
              const s = maxStep / dSLen;
              nextSepX = sepX + dSx * s;
              nextSepY = sepY + dSy * s;
              nextSepZ = sepZ + dSz * s;
            }
          }

          sepX = nextSepX;
          sepY = nextSepY;
          sepZ = nextSepZ;

          // Bound separation offsets against tank glass/bed/surface (zero feedback with castle avoidance!)
          sepX = T.MathUtils.clamp(baseX + sepX, minX, maxX) - baseX;
          sepZ = T.MathUtils.clamp(baseZ + sepZ, minZ, maxZ) - baseZ;
          if (!isBottom && !isFloater) {
            const minSepY = floorHeight(baseX + sepX, baseZ + sepZ) + ry + 0.10;
            sepY = T.MathUtils.clamp(baseY + sepY, minSepY, Math.max(minSepY, maxClearY)) - baseY;
          }

          x = baseX + sepX;
          y = isBottom || isFloater ? baseY : baseY + sepY;
          z = baseZ + sepZ;
        }

        // Enforce continuous C1-smooth castle masonry clearance after separation
        if (visitPhase === 'none' && !isFloater) {
          [x, y, z] = avoidCastleAt(x, y, z, rx, ry);
        } else if (visitPhase === 'returning' && !isFloater) {
          // Prevent peer push from shoving a returning visitor inside the castle envelope before rejoining patrol
          const safeR = ATLANTIS_COLLIDER.bodyRadius + rx * 0.72;
          const dxC = x - CASTLE_CENTER_X;
          const dzC = z - CASTLE_CENTER_Z;
          if (isOverDomeCruiser) {
            const dist = Math.hypot(dxC, dzC);
            const domeMask = T.MathUtils.smoothstep(safeR + 0.90 - dist, 0, 0.90);
            if (domeMask > 0) {
              const roofClearY = Math.min(maxClearY, ATLANTIS_COLLIDER.roofY + ry * 0.72 + 0.04);
              const minDomeY = T.MathUtils.lerp(floorHeight(x, z) + ry + 0.10, roofClearY, domeMask);
              const guardY = Math.min(baseY, minDomeY);
              if (y < guardY) y = guardY;
            }
          } else if (Math.abs(dzC) < safeR) {
            const rightEdgeX = CASTLE_CENTER_X + Math.sqrt(Math.max(0, safeR * safeR - dzC * dzC));
            const guardX = Math.min(baseX, rightEdgeX);
            if (x < guardX) x = guardX;
          }
        }

        // ─── Strict Post-Separation Tank Glass & Bed/Surface Clamp ──────────────────
        x = T.MathUtils.clamp(x, minX, maxX);
        z = T.MathUtils.clamp(z, minZ, maxZ);
        const bed = floorHeight(x, z);
        if (isBottom) {
          const hopDamp = 1 - 0.55 * castleDuck;
          y =
            bed +
            effectiveWidth * (id === 'crab' ? 0.45 : id === 'duplex_hermit_crab' ? 0.34 : 0.18) +
            touch * hopDamp * (isCrabWalker ? 0.22 : 0.17);
        } else if (isFloater) {
          y = SURFACE + 0.018 + 0.032 * Math.sin(bob) + touch * 0.14;
        } else if (inCastle) {
          const vaultMinY = ATLANTIS_COLLIDER.upperFloorY + ry * 0.72;
          const vaultMaxY = ATLANTIS_COLLIDER.upperCeilY - ry * 0.72;
          if (vaultMaxY > vaultMinY) {
            const clampedY = T.MathUtils.clamp(y, vaultMinY, vaultMaxY);
            y = T.MathUtils.lerp(y, clampedY, castleDuck);
          }
        } else {
          const minY = bed + ry + 0.10;
          y = T.MathUtils.clamp(y, minY, Math.max(minY, maxClearY));
        }

        // Publish live separated & clamped 3D bounding ellipsoid to shared peer table
        const selfPeer = peerStates[selfPeerIdx];
        selfPeer.active = !entry;
        selfPeer.x = x;
        selfPeer.y = y;
        selfPeer.z = z;
        selfPeer.rx = rx;
        selfPeer.ry = ry;
        selfPeer.rz = rz;
        selfPeer.inCastle = inCastle;

        // Compute true post-separation displacement for zero-sliding leg locomotion & velocity-aligned headings
        const dx = hasPrev ? x - prevX : 0;
        const dy = hasPrev ? y - prevY : 0;
        const dz = hasPrev ? z - prevZ : 0;
        const stepDist = Math.hypot(dx, dz);
        const speed = dt > 1e-4 ? stepDist / dt : 0;
        prevX = x;
        prevY = y;
        prevZ = z;
        hasPrev = true;

        if (isCrabWalker) {
          // Calibrated physical stride gain so every half-step matches true ground travel (ZERO sliding!)
          const strideGain = (id === 'crab' ? 18.8 : 23.5) / Math.max(0.6, effectiveWidth);
          walkPhase = (walkPhase + Math.min(stepDist, 0.65) * strideGain) % TAU;
          const rawMoveAmt = Math.min(1, speed / 0.42);
          smoothMoveAmt = T.MathUtils.damp(smoothMoveAmt, rawMoveAmt, 10, dt);
          if (Math.abs(dx) > 0.0005) {
            lastMoveDir = dx >= 0 ? 1 : -1;
          }
        }

        // Resolve heading yaw (smooth velocity-aligned head-first turns during castle visits AND separation dodges!)
        let targetYaw = patrol.pyaw;
        if (isCrabWalker) {
          targetYaw = 0.06 + 0.14 * lastMoveDir * smoothMoveAmt;
        } else if (visitPhase !== 'none') {
          if (isFrontSwimmer) {
            const vxNorm = dt > 1e-4 ? T.MathUtils.clamp(dx / (dt * 0.9), -1, 1) : 0;
            targetYaw = 0.12 + 0.24 * vxNorm;
          } else if (visitPhase === 'inside') {
            const uInside = visitDur > 1e-4 ? T.MathUtils.clamp(visitT / visitDur, 0, 1) : 1;
            const turnT = T.MathUtils.smoothstep(uInside, 0.15, 0.88);
            const fromYaw = isSandVisitor ? SAND_ENTRY_YAW : SWIM_ENTRY_YAW;
            const toYaw = isSandVisitor ? SAND_EXIT_YAW : SWIM_EXIT_YAW;
            targetYaw = fromYaw + shortestAngleDiff(fromYaw, toYaw) * turnT;
          } else if (stepDist > 0.00045) {
            // Standard -X facing models: rotateY(yaw) maps (-1,0,0) -> (-cos(yaw), 0, +sin(yaw))
            targetYaw = Math.atan2(dz, -dx);
          } else {
            targetYaw = hasYaw ? currentYaw : patrol.pyaw;
          }
          if (!isBottom && !isFrontSwimmer && dt > 1e-4) {
            visitPitch = -T.MathUtils.clamp(dy / (dt * 1.45), -0.24, 0.24);
          }
        } else if (isDirectionalSwimmer && stepDist > 0.00045) {
          // Blend nose smoothly into actual movement velocity when separation or castle curves deflect the swimmer
          const speedConfidence = T.MathUtils.smoothstep(speed, 0.08, 0.28);
          const deflectMag = Math.hypot(x - patrol.px, z - patrol.pz);
          const dodgeBlend = T.MathUtils.smoothstep(deflectMag, 0.03, 0.30);
          const velBlend = speedConfidence * Math.max(0.22, dodgeBlend * 0.92);
          if (velBlend > 0.01) {
            const velYaw = Math.atan2(dz, -dx);
            targetYaw = patrol.pyaw + shortestAngleDiff(patrol.pyaw, velYaw) * velBlend;
          }
        } else if (isFrontSwimmer && dt > 1e-4) {
          const vxNorm = T.MathUtils.clamp(dx / (dt * 0.95), -1, 1);
          targetYaw = 0.14 + 0.22 * vxNorm;
        }

        if (!hasYaw) {
          currentYaw = targetYaw;
          hasYaw = true;
        } else {
          const yawLambda = isCrabWalker ? 12 : visitPhase !== 'none' ? 5.8 : 8.5;
          currentYaw = dampAngle(currentYaw, targetYaw, yawLambda, dt);
        }

        const rawPitch =
          visitPhase !== 'none'
            ? visitPitch
            : isDirectionalSwimmer && dt > 1e-4
              ? -T.MathUtils.clamp(dy / (dt * 1.85), -0.18, 0.18)
              : 0;
        smoothPitch = T.MathUtils.damp(smoothPitch, rawPitch, 5.5, dt);

        root.position.set(x, y, z);
        root.scale.setScalar(effectiveWidth);

        const bank =
          id === 'manta'
            ? 0.4 + 0.11 * Math.sin(phase)
            : id === 'turtle'
              ? 0.36
              : isFloater
                ? 0.055 * Math.sin(bob)
                : isJelly
                  ? 0.055 * Math.sin(bob * 2 - 0.4)
                  : 0.04 * Math.sin(bob);
        const roll = isBottom
          ? 0
          : isFloater
            ? 0.075 * Math.cos(bob)
            : isJelly
              ? -0.095 * dir * Math.cos(orbit) + 0.05 * Math.sin(bob)
              : visitPhase !== 'none'
                ? smoothPitch + 0.04 * Math.sin(bob - 0.9)
                : smoothPitch + 0.065 * Math.sin(bob - 0.9);
        root.rotation.set(isBottom ? 0 : bank, currentYaw, roll, 'YZX');

        if (isCrabWalker) {
          animal.animate(walkPhase, bob, touch, night, smoothMoveAmt, lastMoveDir);
        } else {
          animal.animate(phase, bob, touch, night, patrol.patMoveAmt, patrol.patMoveDir);
        }

        shadow.position.set(x, bed + 0.037, z);
        shadow.scale.set(
          effectiveWidth * (isBottom ? 1.24 : 1.06),
          1,
          effectiveWidth * (isBottom ? 0.55 : 0.46),
        );
        shadow.material.opacity = isBottom ? 0.45 : 0.19 / (1 + (y - bed) * 0.23);

        if (entry) {
          // Clear the rim, cross the surface at the splash point, then blend into
          // the live swim path so even a moving animal settles without snapping.
          entry.time += dt;
          const flight = Math.min(1, entry.time / SPLASH_DELAY);
          const dive = T.MathUtils.clamp((entry.time - SPLASH_DELAY) / SETTLE_TIME, 0, 1);
          const glide = 1 - (1 - dive) ** 2;
          const size = 0.34 + 0.28 * flight + 0.38 * glide;
          const edge = Math.sign(entry.x) * (W / 2 - 0.54);
          root.position.set(
            T.MathUtils.lerp(T.MathUtils.lerp(edge, entry.x, flight), x, glide),
            T.MathUtils.lerp(SURFACE, y, 1 - (1 - dive) ** 3) +
              (1 - flight) * (H / 2 + 0.04 - SURFACE + 0.82 * flight),
            z * glide,
          );
          root.quaternion.slerp(entry.rotation, 1 - T.MathUtils.smoothstep(dive, 0, 1));
          root.scale.multiplyScalar(size);
          const landing = floorHeight(root.position.x, root.position.z);
          shadow.position.set(root.position.x, landing + 0.037, root.position.z);
          shadow.scale.multiplyScalar(size);
          shadow.material.opacity *= glide;
          if (dive === 1) {
            entry = undefined;
            hasPrev = false;
          }
        }
      },
      lift:
        id === 'oarfish'
          ? 0.15
          : id === 'arowana' || id === 'narwhal' || id === 'salmon' || id === 'koi'
            ? 0.205
            : id === 'manta'
              ? 0.33
              : isBottom
                ? 0.49
                : 0.36,
    };
  });
  return animals;
}

// Place a name close to its owner, preferring the space above the animal.
// Hide a tag if a steep viewing angle leaves no free space for it.
export function labelSchool(
  school: ReturnType<typeof buildSchool>,
  camera: T.OrthographicCamera,
  w: number,
  h: number,
  desktop = false,
) {
  const scale = (h * camera.zoom) / (camera.top - camera.bottom);
  const projected = new T.Vector3();
  const visible = school
    .filter((a) => a.root.visible)
    .map((a) => {
      projected.copy(a.labelPos ?? a.root.position).project(camera);
      const size = (a.labelSize ?? a.root.scale.x) * scale;
      return {
        tag: a.tag,
        x: (projected.x + 1) * 0.5 * w,
        y: (1 - projected.y) * 0.5 * h,
        rx: size * 0.29,
        ry: size * a.lift,
      };
    });
  const occupied = visible.map((o) => ({ ...o, ry: o.ry * 0.73 }));
  for (const o of visible) {
    // Leave extra room for longer English names without forcing a layout
    // measurement after every DOM update in the animation loop.
    const long = (o.tag.textContent?.length ?? 0) >= 6;
    const rx = (w <= 690 ? 26 : 36) + (long ? 6 : 0),
      ry = w <= 690 ? 10 : 13;
    if (o.x < 0 || o.x > w || o.y < 0 || o.y > h) {
      if (!o.tag.hidden) o.tag.hidden = true;
      continue;
    }
    let placed = false;
    for (const [dx, dy] of [
      [0, -1],
      [0, 1],
      [-1, -1],
      [1, -1],
      [-1, 1],
      [1, 1],
      [0, -1.62],
    ]) {
      const x = T.MathUtils.clamp(o.x + dx * rx * 1.35, rx, w - rx),
        y = o.y + dy * (o.ry + ry + 3);
      if (
        y < ry ||
        (desktop && y - ry < 34 && (x - rx < 130 || x + rx > w - 163)) ||
        y > h - ry ||
        occupied.some((b) => Math.abs(x - b.x) < rx + b.rx && Math.abs(y - b.y) < ry + b.ry)
      )
        continue;
      placed = true;
      o.tag.style.transform = 'translate(' + x + 'px,' + y + 'px) translate(-50%,-50%)';
      occupied.push({ x, y, rx, ry, tag: o.tag });
      break;
    }
    if (o.tag.hidden === placed) o.tag.hidden = !placed;
  }
}
