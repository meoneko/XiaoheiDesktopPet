// Stub (see ../PATCHES.md): the page is silent and no upstream sound is bundled.
export const catAudio: any = new Proxy({}, { get: () => () => undefined });

export function sampleTailYowlMouth(_elapsedSec: number): { open: number; width: number } {
  return { open: 0, width: 1 };
}
