import { describe, expect, it } from 'vitest';
import { createDeskInput } from './deskInput';

function desk(hasKey?: (vk: number) => boolean) {
  const down = new Set<number | string>();
  const pressed: number[] = [];
  const input = createDeskInput({
    onKeyDown: (vk) => {
      down.add(vk);
      pressed.push(vk);
    },
    onKeyUp: (vk) => down.delete(vk),
    onMouseDown: (button) => down.add(button),
    onMouseUp: (button) => down.delete(button),
    onMouseWheel: () => {},
    onGlobalMouseMove: () => {},
  }, hasKey);
  const key = (code: number, isDown: boolean) => input.apply({ kind: 'key', key: code, down: isDown });
  return { input, down, pressed, key };
}

describe('desk input', () => {
  it('presses the key it is told of', () => {
    const page = desk();

    page.key(0x42, true);
    expect([...page.down]).toEqual([0x42]);
    page.key(0x42, false);

    expect([...page.down]).toEqual([]);
  });

  it('types a key the layout does not have with a fixed key, and releases that one', () => {
    let isThere = false;
    const page = desk((vk) => isThere || vk !== 0x67);

    page.key(0x67, true);
    // The layout may change while the key is held.
    isThere = true;
    page.key(0x67, false);

    expect(page.pressed).toEqual([0x46]);
    expect([...page.down]).toEqual([]);
  });

  it('types the neutral key with two fixed keys in turn and releases each', () => {
    const page = desk();

    page.key(0, true);
    page.key(0, true);
    page.key(0, false);
    page.key(0, false);

    expect(page.pressed).toEqual([0x46, 0x4a]);
    expect([...page.down]).toEqual([]);
  });

  it('leaves no key and no button down after a reset, and ignores a late release', () => {
    const page = desk();
    page.key(0x42, true);
    page.key(0, true);
    page.input.apply({ kind: 'button', button: 'left', down: true });

    page.input.reset();
    page.key(0, false);

    expect([...page.down]).toEqual([]);
  });
});
