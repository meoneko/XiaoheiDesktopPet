// Stub (see ../PATCHES.md): of the aquarium the pictures the fishing catches are shown with, drawn here because
// upstream's picture files are not bundled, and what the 3D tank and the trade of duplicates need.
import { t } from './i18n';
import type { FishingTreatFlavor } from './fishingTypes';

export type AquariumSpeciesId =
  | 'puffer' | 'turtle' | 'koi' | 'octopus' | 'crab' | 'arowana' | 'manta' | 'narwhal' | 'angler' | 'oarfish';

const WIDTH = 200;
const HEIGHT = 140;
const INK = '#2d1a0e';

type Pen = CanvasRenderingContext2D;

function oval(c: Pen, x: number, y: number, rx: number, ry: number, fill: string, turn = 0): void {
  c.beginPath();
  c.ellipse(x, y, rx, ry, turn, 0, Math.PI * 2);
  c.fillStyle = fill;
  c.fill();
  c.stroke();
}

function shape(c: Pen, points: number[], fill: string): void {
  c.beginPath();
  c.moveTo(points[0], points[1]);
  for (let i = 2; i < points.length; i += 2) {
    c.lineTo(points[i], points[i + 1]);
  }
  c.closePath();
  c.fillStyle = fill;
  c.fill();
  c.stroke();
}

function line(c: Pen, points: number[], width: number, color: string): void {
  c.save();
  c.beginPath();
  c.moveTo(points[0], points[1]);
  c.quadraticCurveTo(points[2], points[3], points[4], points[5]);
  c.lineCap = 'round';
  c.lineWidth = width;
  c.strokeStyle = color;
  c.stroke();
  c.restore();
}

function eye(c: Pen, x: number, y: number): void {
  oval(c, x, y, 8, 8, '#fff');
  oval(c, x + 2, y, 3.5, 3.5, INK);
}

// A fish looking right: tail, body, eye.
function fish(c: Pen, rx: number, ry: number, color: string): void {
  shape(c, [100 - rx + 8, 70, 100 - rx - 30, 70 - ry * 0.8, 100 - rx - 30, 70 + ry * 0.8], color);
  oval(c, 100, 70, rx, ry, color);
  eye(c, 100 + rx * 0.6, 62);
}

const DRAWINGS: Record<AquariumSpeciesId, (c: Pen, color: string) => void> = {
  puffer: (c, color) => {
    for (let a = 0; a < Math.PI * 2; a += Math.PI / 6) {
      line(c, [100, 70, 100, 70, 100 + Math.cos(a) * 58, 70 + Math.sin(a) * 58], 5, INK);
    }
    fish(c, 48, 48, color);
  },
  turtle: (c, color) => {
    for (const [x, y] of [[55, 105], [140, 105], [55, 42], [140, 42]]) {
      oval(c, x, y, 22, 11, color, x < 100 === y > 70 ? -0.6 : 0.6);
    }
    oval(c, 168, 70, 22, 18, color);
    oval(c, 96, 70, 60, 44, '#3f7d52');
    oval(c, 96, 70, 30, 20, '#5fa36f');
    eye(c, 176, 64);
  },
  koi: (c, color) => {
    fish(c, 62, 30, '#fff7ed');
    oval(c, 82, 62, 20, 14, color);
    oval(c, 118, 80, 16, 10, color);
  },
  octopus: (c, color) => {
    for (const x of [45, 67, 89, 111, 133, 155]) {
      line(c, [100 + (x - 100) * 0.4, 70, x, 105, x + (x < 100 ? -18 : 18), 125], 13, color);
    }
    oval(c, 100, 56, 44, 40, color);
    eye(c, 84, 62);
    eye(c, 116, 62);
  },
  // The board it holds is where drawCrabSignText writes.
  crab: (c, color) => {
    for (const x of [-1, 1]) {
      line(c, [100 + x * 30, 100, 100 + x * 70, 95, 100 + x * 72, 130], 9, color);
      line(c, [100 + x * 30, 90, 100 + x * 70, 70, 100 + x * 62, 48], 11, color);
      oval(c, 100 + x * 62, 40, 17, 15, color);
    }
    shape(c, [52, 6, 148, 6, 148, 40, 52, 40], '#fde9c3');
    oval(c, 100, 92, 46, 30, color);
    eye(c, 85, 74);
    eye(c, 115, 74);
  },
  arowana: (c, color) => {
    fish(c, 70, 22, color);
    line(c, [166, 74, 180, 76, 186, 66], 3, INK);
  },
  manta: (c, color) => {
    line(c, [60, 70, 30, 80, 8, 66], 5, INK);
    shape(c, [60, 70, 105, 8, 135, 55, 175, 62, 175, 78, 135, 85, 105, 132], color);
    eye(c, 155, 62);
  },
  narwhal: (c, color) => {
    shape(c, [140, 56, 198, 22, 150, 66], '#fff7ed');
    fish(c, 60, 32, color);
  },
  angler: (c, color) => {
    line(c, [120, 36, 170, 0, 182, 34], 4, INK);
    oval(c, 182, 38, 9, 9, '#fef9c3');
    fish(c, 54, 44, '#6b4f3a');
    shape(c, [150, 82, 138, 90, 140, 76, 128, 92, 126, 80], color);
  },
  oarfish: (c, color) => {
    line(c, [10, 92, 60, 20, 105, 72], 24, '#e2e8f0');
    line(c, [105, 72, 140, 112, 168, 70], 24, '#e2e8f0');
    line(c, [168, 62, 170, 20, 140, 16], 7, color);
    oval(c, 170, 68, 20, 17, '#e2e8f0');
    eye(c, 176, 64);
  },
};

const pictures = new Map<AquariumSpeciesId, string>();

function picture(id: AquariumSpeciesId, color: string): string {
  let url = pictures.get(id);
  if (!url) {
    const canvas = document.createElement('canvas');
    canvas.width = WIDTH;
    canvas.height = HEIGHT;
    const pen = canvas.getContext('2d')!;
    pen.strokeStyle = INK;
    pen.lineWidth = 3;
    pen.lineJoin = 'round';
    DRAWINGS[id](pen, color);
    url = canvas.toDataURL();
    pictures.set(id, url);
  }
  return url;
}

const species = (id: AquariumSpeciesId, rarityColor: string, bubbleColor: string) => ({
  rarityColor,
  bubbleColor,
  get spriteUrl() {
    return picture(id, rarityColor);
  },
});

export const AQUARIUM_SPECIES_MAP = {
  puffer: species('puffer', '#86efac', '#fef08a'),
  turtle: species('turtle', '#60a5fa', '#86efac'),
  koi: species('koi', '#fb923c', '#fed7aa'),
  octopus: species('octopus', '#f472b6', '#fbcfe8'),
  crab: species('crab', '#c084fc', '#fda4af'),
  arowana: species('arowana', '#facc15', '#fde047'),
  manta: species('manta', '#a78bfa', '#c4b5fd'),
  narwhal: species('narwhal', '#67e8f9', '#a5f3fc'),
  angler: species('angler', '#fbbf24', '#fde047'),
  oarfish: species('oarfish', '#fb7185', '#fda4af'),
};

export function isLiveAquariumSpeciesId(id: string): id is AquariumSpeciesId {
  return Object.prototype.hasOwnProperty.call(AQUARIUM_SPECIES_MAP, id);
}

// The words on the board the crab holds, placed as upstream places them.
export function drawCrabSignText(ctx: CanvasRenderingContext2D, width: number, height: number, _locale: string): void {
  ctx.save();
  ctx.translate(-0.006 * width, -0.337 * height);
  ctx.rotate(-0.0604);
  ctx.font = `800 ${Math.min(height * 0.095, width * 0.088).toFixed(1)}px system-ui, sans-serif`;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillStyle = '#8b1e16';
  ctx.fillText('Nghỉ tay', 0, 0.5, 0.44 * width);
  ctx.restore();
}

// The tank species of upstream without the co-op ones: the treat a duplicate becomes, and the pace of the tail.
const TANK: [id: string, flavor: FishingTreatFlavor, treats: number, waveFreq: number][] = [
  ['oarfish', 'lobster', 5, 7.4],
  ['angler', 'lobster', 4, 4.4],
  ['narwhal', 'salmon', 4, 4.8],
  ['manta', 'lobster', 3, 3.8],
  ['arowana', 'lobster', 3, 5.2],
  ['lobster', 'lobster', 2, 4],
  ['crab', 'lobster', 2, 0],
  ['turtle', 'chicken', 2, 3.4],
  ['koi', 'salmon', 2, 5],
  ['octopus', 'salmon', 2, 4.2],
  ['salmon', 'salmon', 1, 5.4],
  ['puffer', 'chicken', 1, 4.5],
];

// The id of a tank species. Plain text, as the tank engine also compares it with ids that are not bundled.
export type TankSpeciesId = string;
export type AquariumTimeTheme = 'day' | 'sunset' | 'night';
export type AquariumDockSide = 'left' | 'right';

export interface AquariumSpeciesSpec {
  id: TankSpeciesId;
  name: string;
  bio: string;
  treatFlavor: FishingTreatFlavor;
  treatYield: number;
  waveFreq: number;
}

export interface AquariumFishEntry {
  speciesId: TankSpeciesId;
}

export const TANK_SPECIES: Record<TankSpeciesId, AquariumSpeciesSpec> = Object.fromEntries(
  TANK.map(([id, treatFlavor, treatYield, waveFreq]) => [
    id,
    {
      id,
      name: t(`fishing.catch_${id}_short`),
      bio: t(`fishing.catch_${id}_desc`),
      treatFlavor,
      treatYield,
      waveFreq,
    },
  ]),
);

export function resolveAquariumThemeByClock(now = new Date()): AquariumTimeTheme {
  const minutes = now.getHours() * 60 + now.getMinutes();
  // Day from 6:00, sunset from 17:00, night from 19:30.
  if ((minutes >= 360) && (minutes < 1020)) {
    return 'day';
  }
  return (minutes >= 1020) && (minutes < 1170) ? 'sunset' : 'night';
}

export function getCrabSignText(_locale: string): string {
  return 'Nghỉ tay';
}
