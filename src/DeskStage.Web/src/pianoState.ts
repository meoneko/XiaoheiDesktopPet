import type { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import { BUILTIN_PIECE_META, type BuiltinPieceMetaId } from '../kurocat/src/piano/pianoPieceMeta';
import type { SectionData } from './progressSection';

// The three ways to play: counted keys of any app call for the notes, the keyboard of the focused piano plays
// them, or the cat plays alone.
export const PIANO_WAYS = ['type', 'free', 'listen'] as const;
export type PianoWay = (typeof PIANO_WAYS)[number];

export interface PianoSave {
  mode: PianoWay;
  piece: BuiltinPieceMetaId;
  // How often each piece was played to its end.
  plays: Partial<Record<BuiltinPieceMetaId, number>>;
}

// What the page hands the piano, and what the piano wants to hear about.
export interface PianoDesk {
  engine: KuroCatEngine3D;
  canvas: HTMLCanvasElement;
  load(): void;
  save(data: SectionData): void;
  // The effects channel, 0 when muted or not yet told.
  sound(): number;
  // Asks the host for the keyboard, or gives it back.
  keyboard(isHeld: boolean): void;
  exit(): void;
  listener?: {
    progress(data: SectionData): void;
    sound(): void;
    privacy(): void;
    // One counted key. Which key is never said.
    typed(): void;
  };
}

export const PIECE_IDS = Object.keys(BUILTIN_PIECE_META) as BuiltinPieceMetaId[];

const isPiece = (id: unknown): id is BuiltinPieceMetaId => PIECE_IDS.includes(id as BuiltinPieceMetaId);

// The section as saved, or free play of the first piece for the empty one.
export function toState(data: SectionData): PianoSave {
  const plays: PianoSave['plays'] = {};
  const counts = (data.plays ?? {}) as Record<string, unknown>;
  for (const id of PIECE_IDS) {
    const count = counts[id];
    if (typeof count === 'number' && Number.isInteger(count) && count > 0) {
      plays[id] = count;
    }
  }
  return {
    mode: PIANO_WAYS.includes(data.mode as PianoWay) ? (data.mode as PianoWay) : 'free',
    piece: isPiece(data.piece) ? data.piece : 'fur-elise',
    plays,
  };
}
