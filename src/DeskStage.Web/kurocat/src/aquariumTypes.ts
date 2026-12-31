// Stub (see ../PATCHES.md): of the aquarium only the pictures the fishing catches are shown with.
import pufferUrl from './assets/aquarium/puffer.webp';
import turtleUrl from './assets/aquarium/turtle.webp';
import koiUrl from './assets/aquarium/koi.webp';
import octopusUrl from './assets/aquarium/octopus.webp';
import crabUrl from './assets/aquarium/crab.webp';
import arowanaUrl from './assets/aquarium/arowana.webp';
import mantaUrl from './assets/aquarium/manta.webp';
import narwhalUrl from './assets/aquarium/narwhal.webp';
import anglerUrl from './assets/aquarium/angler.webp';
import oarfishUrl from './assets/aquarium/oarfish.webp';

export type AquariumSpeciesId = 'puffer' | 'turtle' | 'koi' | 'octopus' | 'crab' | 'arowana' | 'manta' | 'narwhal' | 'angler' | 'oarfish';

export const AQUARIUM_SPECIES_MAP: Record<AquariumSpeciesId, { spriteUrl: string; rarityColor: string; bubbleColor: string }> = {
  puffer: { spriteUrl: pufferUrl, rarityColor: '#86efac', bubbleColor: '#fef08a' },
  turtle: { spriteUrl: turtleUrl, rarityColor: '#60a5fa', bubbleColor: '#86efac' },
  koi: { spriteUrl: koiUrl, rarityColor: '#fb923c', bubbleColor: '#fed7aa' },
  octopus: { spriteUrl: octopusUrl, rarityColor: '#f472b6', bubbleColor: '#fbcfe8' },
  crab: { spriteUrl: crabUrl, rarityColor: '#c084fc', bubbleColor: '#fda4af' },
  arowana: { spriteUrl: arowanaUrl, rarityColor: '#facc15', bubbleColor: '#fde047' },
  manta: { spriteUrl: mantaUrl, rarityColor: '#a78bfa', bubbleColor: '#c4b5fd' },
  narwhal: { spriteUrl: narwhalUrl, rarityColor: '#67e8f9', bubbleColor: '#a5f3fc' },
  angler: { spriteUrl: anglerUrl, rarityColor: '#fbbf24', bubbleColor: '#fde047' },
  oarfish: { spriteUrl: oarfishUrl, rarityColor: '#fb7185', bubbleColor: '#fda4af' },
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
