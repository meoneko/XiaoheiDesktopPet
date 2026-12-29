import { describe, expect, it } from 'vitest';
import type { CatSkinConfig } from '../kurocat/src/catSkins';
import { connectHostBridge, type BridgeMessage } from './hostBridge';

function connect() {
  const sent: BridgeMessage[] = [];
  const applied: CatSkinConfig[] = [];
  let listener: (event: { data: unknown }) => void = () => {};
  connectHostBridge(
    {
      postMessage: (message) => sent.push(message),
      addEventListener: (_type, added) => {
        listener = added;
      },
    },
    { onSettings: ({ cat }) => applied.push(cat) },
  );
  return { sent, applied, receive: (data: unknown) => listener({ data }) };
}

const colors = { fur: '#f7a44c', innerEar: '#ffe3c4', pupil: '#2d1a0e', blush: '#ff7b7b' };
const settings = (id: string, more: object = {}) => ({
  version: 1,
  type: 'settings_sync',
  payload: { skin: { id, name: 'Mochi Trắng', ...colors, ...more } },
});
const error = (reason: string, type: string) => ({ version: 1, type: 'bridge_error', payload: { reason, type } });

describe('host bridge', () => {
  it('says it is ready once it listens', () => {
    expect(connect().sent).toEqual([{ version: 1, type: 'desk_ready', payload: {} }]);
  });

  it('uses the tuned cat for the two skins that have one', () => {
    const page = connect();

    page.receive(settings('calico'));
    page.receive(settings('xiaohei'));

    expect(page.applied.map((cat) => cat.name)).toEqual(['Tam Thể', 'Tiểu Hắc']);
    expect(page.sent).toHaveLength(1);
  });

  it.each([
    ['plain', {}, { pattern: 'solid', furColor: '#f7a44c' }],
    ['striped', { stripe: '#c96a1b' }, { pattern: 'tabby', stripeColor: '#c96a1b' }],
    ['patched', { patchA: '#ee933c', patchB: '#2a262b' }, { pattern: 'calico', maskColor: '#ee933c', calicoPatchColor: '#2a262b' }],
  ])('builds a %s skin from its colors', (_name, markings, expected) => {
    const page = connect();

    page.receive(settings('mine', markings));

    expect(page.applied[0]).toMatchObject({ id: 'skin-mine', name: 'Mochi', ...expected });
  });

  it.each([
    ['#26232a', '#ffffff'],
    ['#f7a44c', '#2d1a0e'],
  ])('gives fur %s eyes that show on it', (fur, eyes) => {
    const page = connect();

    page.receive(settings('mine', { fur }));

    expect(page.applied[0].eyeColorTop).toBe(eyes);
  });

  it.each([
    ['an unknown type', { version: 1, type: 'fly', payload: {} }, error('unknown_type', 'fly')],
    ['an unknown version', { ...settings('calico'), version: 2 }, error('unknown_version', 'settings_sync')],
    ['a color that is none', settings('mine', { fur: 'url(x)' }), error('malformed', 'settings_sync')],
    ['no payload', { version: 1, type: 'settings_sync' }, error('malformed', 'settings_sync')],
    ['no type', { version: 1, payload: {} }, error('malformed', '')],
    ['not an object', 'hello', error('malformed', '')],
    ['nothing', null, error('malformed', '')],
  ])('answers %s with bridge_error and keeps working', (_name, message, answer) => {
    const page = connect();

    page.receive(message);
    page.receive(settings('calico'));

    expect(page.sent.slice(1)).toEqual([answer]);
    expect(page.applied.map((cat) => cat.id)).toEqual(['calico']);
  });

  it.each([1, 2])('never answers a bridge_error of version %i, so two sides cannot loop', (version) => {
    const page = connect();

    page.receive({ ...error('unknown_type', 'desk_ready'), version });

    expect(page.sent).toHaveLength(1);
  });
});
