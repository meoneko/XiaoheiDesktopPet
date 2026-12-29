// Stub (see ../PATCHES.md): the handover film between upstream cats is not bundled.
export class CastHandover {
  [member: string]: any;
  state = 'failed';
  constructor(
    _anchor: unknown,
    _previous: string,
    _next: string,
    _pixelsPerUnit: () => number,
    _expandStage?: (film: any) => unknown,
    ..._rest: unknown[]
  ) {}
  dispose(): void {}
}

export function disposeSharedActorLayer(): void {}
