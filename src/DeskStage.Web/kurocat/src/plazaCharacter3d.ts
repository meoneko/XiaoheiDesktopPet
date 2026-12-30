// Stub (see ../PATCHES.md): the Skins Plaza and GLB skin import are out of scope.
export type PlazaCharacter3DInput =
  | { kind: 'procedural_3d'; id: string; procedural3d: any }
  | { kind: 'glb_3d'; id: string; glb3d: any };

export const PlazaProcedural3DAdapter: new (...args: unknown[]) => any = undefined as any;
export const PlazaGlb3DAdapter: new (
  id: string,
  spec: unknown,
  onLoad: () => void,
  onError: (error: unknown) => void,
) => any = undefined as any;
