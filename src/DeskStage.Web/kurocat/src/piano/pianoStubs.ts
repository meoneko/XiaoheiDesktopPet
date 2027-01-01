// Our stand-ins for the upstream modules the piano stage imports and we do not bundle: the excluded second
// performer, the result posters and the translations of the piece names.
import * as THREE from 'three';
import type { ClassicalPianoPerformance } from './pianoAudio';

export class PianoNaiwa3D {
  constructor(_root: THREE.Object3D, _onReady: () => void) {}
  setActive(_isActive: boolean) {}
  update(_dt: number, _perf: ClassicalPianoPerformance, _headYawBias: number, _isPrivate: boolean) {}
  dispose() {}
}

export const cropCanvasOpaqueDataUrl = (_canvas: HTMLCanvasElement, _padding: number): string => '';
export const resolvePianoLocale = () => 'vi';
export const getLocalizedPieceTitle = (_id: string, title: string, _locale?: string) => title;
export const getLocalizedPieceComposer = (_id: string, composer: string, _locale?: string) => composer;

// A floating note drawn in code: the signs upstream writes as text count as emoji here. Kind 1 has one head,
// 2 has one head and a flag, 3 has two heads under a beam.
export function makeNoteTexture(kind: string): THREE.CanvasTexture {
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = 96;
  const context = canvas.getContext('2d')!;
  context.fillStyle = context.strokeStyle = '#fde68a';
  context.lineWidth = 5;
  const note = (x: number, y: number) => {
    context.beginPath();
    context.ellipse(x, y, 11, 8, -0.4, 0, Math.PI * 2);
    context.fill();
    context.fillRect(x + 6, y - 44, 5, 44);
  };
  if (kind === '3') {
    note(22, 70);
    note(62, 70);
    context.fillRect(28, 26, 45, 9);
  } else {
    note(36, 70);
    if (kind === '2') {
      context.beginPath();
      context.moveTo(45, 28);
      context.quadraticCurveTo(68, 40, 58, 58);
      context.stroke();
    }
  }
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  return texture;
}
