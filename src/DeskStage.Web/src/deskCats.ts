import type { CatSkinConfig } from '../kurocat/src/catSkins';

// Tuned by hand to look like their 2D pictures; every other skin is built from its colors.
const TUNED_CATS: readonly CatSkinConfig[] = [
  {
    id: 'xiaohei',
    name: 'Tiểu Hắc',
    builtin: false,
    pattern: 'solid',
    furColor: '#1b191e',
    earInnerColor: '#79cfae',
    earShape: 'tall',
    earScale: 1.3,
    faceShape: 'round',
    eyeColorTop: '#ffffff',
    eyeColorBottom: '#f4f7f4',
    pupilColor: '#141218',
    pupilShape: 'round',
    pupilScale: 1.25,
    eyeScale: 1.12,
    eyeCatchlight: true,
    eyeCatchlightStyle: 'single',
    eyebrowStyle: 'none',
    bodyChubbiness: 0.88,
    accentColor: '#79cfae',
    accentSideColor: '#3f9c7a',
  },
  {
    id: 'calico',
    name: 'Tam Thể',
    builtin: false,
    pattern: 'calico',
    furColor: '#fffdf8',
    maskColor: '#ee933c',
    calicoPatchColor: '#2a262b',
    earInnerColor: '#ffc2cc',
    faceShape: 'round',
    eyeColorTop: '#3a2a22',
    eyeColorBottom: '#6b4a36',
    pupilColor: '#120d0b',
    pupilShape: 'round',
    pupilScale: 1.2,
    eyeCatchlight: true,
    eyeCatchlightStyle: 'single',
    noseColor: '#ef95a2',
    blushColor: '#ff9aa8',
    accentColor: '#f0a35c',
    accentSideColor: '#c06f22',
  },
];

const COLOR = /^#[0-9a-f]{6}$/i;
const isColor = (value: unknown): value is string => typeof value === 'string' && COLOR.test(value);

const DARK_FUR_BRIGHTNESS = 0x50;
const isDark = (color: string) =>
  Math.max(...[1, 3, 5].map((start) => parseInt(color.slice(start, start + 2), 16))) < DARK_FUR_BRIGHTNESS;

// The engine cuts a longer name in the middle of a word.
const TAG_NAME_LENGTH = 8;
const toTagName = (name: string) =>
  name.split(' ').reduce((tag, word) => (`${tag} ${word}`.length <= TAG_NAME_LENGTH ? `${tag} ${word}` : tag));

export function toDeskCat(skin: unknown): CatSkinConfig | undefined {
  const { id, name, fur, innerEar, pupil, blush, stripe, patchA, patchB } = (skin ?? {}) as Record<string, unknown>;
  if (typeof id !== 'string' || typeof name !== 'string') return undefined;
  if (![fur, innerEar, pupil, blush].every(isColor)) return undefined;

  const eyes = isDark(fur as string) ? '#ffffff' : (pupil as string);
  const cat: CatSkinConfig = {
    // The engine treats some ids of its own in a special way; a user's skin must not hit one.
    id: `skin-${id}`,
    name: toTagName(name),
    builtin: false,
    pattern: 'solid',
    furColor: fur as string,
    earInnerColor: innerEar as string,
    faceShape: 'round',
    eyeColorTop: eyes,
    eyeColorBottom: eyes,
    pupilColor: pupil as string,
    pupilShape: 'round',
    pupilScale: 1.2,
    eyeCatchlight: true,
    eyeCatchlightStyle: 'single',
    noseColor: blush as string,
    blushColor: blush as string,
    accentColor: fur as string,
  };
  if (isColor(stripe)) {
    Object.assign(cat, { pattern: 'tabby', stripeColor: stripe, tailStripes: true });
  } else if (isColor(patchA) && isColor(patchB)) {
    Object.assign(cat, { pattern: 'calico', maskColor: patchA, calicoPatchColor: patchB });
  }

  return TUNED_CATS.find((tuned) => tuned.id === id) ?? cat;
}
