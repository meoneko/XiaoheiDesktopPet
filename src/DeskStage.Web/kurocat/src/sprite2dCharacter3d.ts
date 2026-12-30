// Stub (see ../PATCHES.md): 2D sprite characters are out of scope.
type Sprite2DLayer = { assetId?: string; dataUrl?: string; url?: string };

export type Sprite2DCharacter3DInput =
  | { kind: 'sprite_2d'; id: string; sprite2d: { layers?: Record<string, Sprite2DLayer>; animeChibi?: { enabled?: boolean } } }
  | { kind: 'dafeiyu_2d'; id: 'dafeiyu' };

export const Sprite2DCharacter3DAdapter: new (
  spec: unknown,
  onLoad: () => void,
  onError: (error: unknown) => void,
) => any = undefined as any;
