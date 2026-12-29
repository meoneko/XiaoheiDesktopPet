// The host sends this one code for every key at Anonymous Typing.
const NEUTRAL_KEY = 0;
// F and J, taken in turn, so that both paws type and neither says what the user typed.
const STAND_INS = [0x46, 0x4a];

export type DeskInputEvent =
  | { kind: 'key'; key: number; down: boolean }
  | { kind: 'button'; button: string; down: boolean }
  | { kind: 'wheel'; delta: number }
  | { kind: 'pointer'; x: number; y: number };

export interface TypingCat {
  onKeyDown(vk: number): void;
  onKeyUp(vk: number): void;
  onMouseDown(button: string): void;
  onMouseUp(button: string): void;
  onMouseWheel(delta: number): void;
  onGlobalMouseMove(x: number, y: number): void;
}

export function createDeskInput(cat: TypingCat) {
  const keys = new Set<number>();
  const buttons = new Set<string>();
  const standing: number[] = [];
  let turn = 0;

  const press = (key: number, down: boolean) => {
    let vk: number | undefined = key;
    if (key === NEUTRAL_KEY) {
      vk = down ? STAND_INS[turn++ % STAND_INS.length] : standing.shift();
      if (down) {
        standing.push(vk!);
      }
    }
    if (vk === undefined) {
      return;
    }
    if (down) {
      keys.add(vk);
      cat.onKeyDown(vk);
    } else {
      keys.delete(vk);
      cat.onKeyUp(vk);
    }
  };

  return {
    apply(event: DeskInputEvent) {
      if (event.kind === 'key') {
        press(event.key, event.down);
      } else if (event.kind === 'wheel') {
        cat.onMouseWheel(event.delta);
      } else if (event.kind === 'pointer') {
        cat.onGlobalMouseMove(event.x, event.y);
      } else if (event.down) {
        buttons.add(event.button);
        cat.onMouseDown(event.button);
      } else {
        buttons.delete(event.button);
        cat.onMouseUp(event.button);
      }
    },
    reset() {
      keys.forEach((vk) => cat.onKeyUp(vk));
      buttons.forEach((button) => cat.onMouseUp(button));
      keys.clear();
      buttons.clear();
      standing.length = 0;
    },
  };
}
