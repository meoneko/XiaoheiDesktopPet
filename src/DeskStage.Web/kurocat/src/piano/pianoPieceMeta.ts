// Lightweight metadata index for lazy score-pack loading in KuroCat (18 pieces here).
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
  'fur-elise': {
    title: 'Für Elise',
    composer: 'Beethoven',
    tempoBpm: 112,
    timeSig: '3/8',
    keySignature: 'A Minor',
    category: 'classical',
    pack: 'classical',
  },
  'canon-d': {
    title: 'Canon cung Rê trưởng',
    composer: 'Pachelbel',
    tempoBpm: 64,
    timeSig: '4/4',
    keySignature: 'D Major',
    category: 'classical',
    pack: 'classical',
  },
  'minuet-g': {
    title: 'Minuet cung Sol trưởng',
    composer: 'Bach (Petzold)',
    tempoBpm: 124,
    timeSig: '3/4',
    keySignature: 'G Major',
    category: 'classical',
    pack: 'classical',
  },
  'moonlight': {
    title: 'Sonata Ánh trăng',
    composer: 'Beethoven',
    tempoBpm: 65,
    timeSig: '4/4',
    keySignature: 'C# Minor',
    category: 'classical',
    pack: 'classical',
  },
  'clair-de-lune': {
    title: 'Clair de Lune',
    composer: 'Debussy',
    tempoBpm: 60,
    timeSig: '3/8',
    keySignature: 'Db Major',
    category: 'classical',
    pack: 'lyrical',
  },
  'gymnopedie-1': {
    title: 'Gymnopédie số 1',
    composer: 'Satie',
    tempoBpm: 72,
    timeSig: '3/4',
    keySignature: 'D Major',
    category: 'classical',
    pack: 'lyrical',
  },
  'chopin-nocturne-op9-2': {
    title: 'Dạ khúc Op. 9 số 2',
    composer: 'Chopin',
    tempoBpm: 108,
    timeSig: '3/8',
    keySignature: 'Eb Major',
    category: 'classical',
    pack: 'lyrical',
  },
  'liebestraum-3': {
    title: 'Giấc mơ tình yêu số 3',
    composer: 'Liszt',
    tempoBpm: 105,
    timeSig: '3/4',
    keySignature: 'Ab Major',
    category: 'classical',
    pack: 'lyrical',
  },
  'bach-prelude-c': {
    title: 'Prelude cung Đô trưởng',
    composer: 'Bach',
    tempoBpm: 60,
    timeSig: '4/4',
    keySignature: 'C Major',
    category: 'classical',
    pack: 'lyrical',
  },
  'hungarian-rhapsody-2': {
    title: 'Rhapsody Hungary số 2',
    composer: 'Liszt',
    tempoBpm: 120,
    timeSig: '4/4',
    keySignature: 'C# Minor',
    category: 'classical',
    pack: 'virtuosoMaster',
  },
  'turkish-march': {
    title: 'Hành khúc Thổ Nhĩ Kỳ',
    composer: 'Mozart',
    tempoBpm: 120,
    timeSig: '4/4',
    keySignature: 'A Minor',
    category: 'classical',
    pack: 'virtuosoMaster',
  },
  'la-campanella': {
    title: 'La Campanella',
    composer: 'Liszt',
    tempoBpm: 96,
    timeSig: '3/8',
    keySignature: 'G# Minor',
    category: 'classical',
    pack: 'virtuosoMaster',
  },
  'fantaisie-impromptu': {
    title: 'Fantaisie-Impromptu',
    composer: 'Chopin',
    tempoBpm: 94,
    timeSig: '4/4',
    keySignature: 'C# Minor',
    category: 'classical',
    pack: 'virtuosoMaster',
  },
  'mountain-king': {
    title: 'Trong hang vua núi',
    composer: 'Grieg',
    tempoBpm: 113,
    timeSig: '4/4',
    keySignature: 'B Minor',
    category: 'classical',
    pack: 'lively',
  },
  'the-entertainer': {
    title: 'The Entertainer',
    composer: 'Joplin',
    tempoBpm: 72,
    timeSig: '4/4',
    keySignature: 'C Major',
    category: 'classical',
    pack: 'lively',
  },
  'sugar-plum-fairy': {
    title: 'Vũ khúc Nàng tiên Kẹo',
    composer: 'Tchaikovsky',
    tempoBpm: 55,
    timeSig: '4/4',
    keySignature: 'E Minor',
    category: 'classical',
    pack: 'lively',
  },
  'hungarian-dance-5': {
    title: 'Vũ khúc Hungary số 5',
    composer: 'Brahms',
    tempoBpm: 94,
    timeSig: '4/4',
    keySignature: 'G Minor',
    category: 'classical',
    pack: 'lively',
  },
  'minute-waltz': {
    title: 'Minute Waltz',
    composer: 'Chopin',
    tempoBpm: 196,
    timeSig: '3/4',
    keySignature: 'Db Major',
    category: 'classical',
    pack: 'lively',
  },
} as const satisfies Record<string, BuiltinPieceMetaRecord>;

export type BuiltinPieceMetaId = keyof typeof BUILTIN_PIECE_META;
