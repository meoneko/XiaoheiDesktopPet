import { describe, expect, it } from 'vitest';
import { createDeskInput } from './deskInput';

function desk(hasKey?: (vk: number) => boolean) {
  let time = 10_000;
  const down = new Set<number | string>();
  const pressed: number[] = [];
  const input = createDeskInput(
    {
    onKeyDown: (vk) => {
      down.add(vk);
      pressed.push(vk);
    },
    onKeyUp: (vk) => down.delete(vk),
    onMouseDown: (button) => down.add(button),
    onMouseUp: (button) => down.delete(button),
    onMouseWheel: () => {},
    onGlobalMouseMove: () => {},
    },
    hasKey,
    () => time,
  );
  const key = (code: number, isDown: boolean) => input.apply({ kind: 'key', key: code, down: isDown });
  const wait = (ms: number) => (time += ms);
  return { input, down, pressed, key, wait };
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

  it('types for a coding agent, a key down and then up, until told to stop', () => {
    const page = desk();
    page.input.setAgentCoding(true);

    page.input.tick();
    expect([...page.down]).toEqual([0x46]);
    page.input.tick();
    expect([...page.down]).toEqual([]);
    page.input.tick();
    page.input.setAgentCoding(false);
    page.input.tick();

    expect([...page.down]).toEqual([]);
    expect(page.pressed).toEqual([0x46, 0x4a]);
  });

  it('gives way to the keys of the user and comes back after a pause', () => {
    const page = desk();
    page.input.setAgentCoding(true);
    page.input.tick();

    page.key(0x42, true);
    expect([...page.down]).toEqual([0x42]);
    page.wait(5000);
    page.input.tick();
    expect([...page.down]).toEqual([0x42]);
    page.key(0x42, false);
    page.wait(1999);
    page.input.tick();
    expect([...page.down]).toEqual([]);
    page.wait(1);
    page.input.tick();

    expect(page.down.size).toBe(1);
  });

  it('lets a mood play out before it types for an agent again', () => {
    const page = desk();
    page.input.setAgentCoding(true);
    page.input.tick();

    page.input.restAgent();
    page.wait(5_900);
    page.input.tick();
    expect([...page.down]).toEqual([]);
    page.wait(100);
    page.input.tick();

    expect(page.down.size).toBe(1);
  });

  it('does not type for an agent behind the Privacy Shield', () => {
    const page = desk();
    page.input.setAgentCoding(true);
    page.input.tick();

    page.input.setShield(true);
    page.input.tick();
    expect([...page.down]).toEqual([]);
    page.input.setShield(false);
    page.input.tick();

    expect(page.down.size).toBe(1);
  });
});
