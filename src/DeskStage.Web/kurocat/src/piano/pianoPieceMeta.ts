// Lightweight metadata index for lazy score-pack loading in KuroCat (26 curated pieces).
// Zero static imports of heavy PackedStep[] score arrays!

export type PianoScoreCategory = 'classical' | 'jay' | 'beyond' | 'cpop' | 'douyin' | 'anime' | 'virtuoso';

export type PianoScorePackKey =
  | 'classical'
  | 'lyrical'
  | 'virtuosoMaster'
  | 'lively'
  | 'featured'
  | 'time-machine';

export interface BuiltinPieceMetaRecord {
  title: string;
  composer: string;
  tempoBpm: number;
  timeSig: '3/4' | '4/4' | '3/8';
  keySignature: string;
  category: PianoScoreCategory;
  pack: PianoScorePackKey;
  vocalStem?: string;
  vocalGain?: number;
}

export const BUILTIN_PIECE_META = {
  "fur-elise": {
    "title": "Für Elise",
    "composer": "Beethoven · WoO 59",
    "tempoBpm": 112,
    "timeSig": "3/8",
    "keySignature": "A Minor",
    "category": "classical",
    "pack": "classical"
  },
} as const satisfies Record<string, BuiltinPieceMetaRecord>;

export type BuiltinPieceMetaId = keyof typeof BUILTIN_PIECE_META;
