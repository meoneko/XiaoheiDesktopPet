import { describe, expect, it } from 'vitest';
import { connectHostBridge, type BridgeMessage, type DeskSettings } from './hostBridge';

function connect() {
  const sent: BridgeMessage[] = [];
  const applied: DeskSettings[] = [];
  let listener: (event: { data: unknown }) => void = () => {};
  connectHostBridge(
    {
      postMessage: (message) => sent.push(message),
      addEventListener: (_type, added) => {
        listener = added;
      },
    },
    { onSettings: (settings) => applied.push(settings) },
  );
  return { sent, applied, receive: (data: unknown) => listener({ data }) };
}

const settings = (cat: unknown) => ({ version: 1, type: 'settings_sync', payload: { cat } });
const error = (reason: string, type: string) => ({ version: 1, type: 'bridge_error', payload: { reason, type } });

describe('host bridge', () => {
  it('says it is ready once it listens', () => {
    expect(connect().sent).toEqual([{ version: 1, type: 'desk_ready', payload: {} }]);
  });

  it('hands the chosen cat to the page', () => {
    const page = connect();

    page.receive(settings('calico'));
    page.receive(settings('xiaohei'));

    expect(page.applied).toEqual([{ cat: 'calico' }, { cat: 'xiaohei' }]);
    expect(page.sent).toHaveLength(1);
  });

  it.each([
    ['an unknown type', { version: 1, type: 'fly', payload: {} }, error('unknown_type', 'fly')],
    ['an unknown version', { ...settings('calico'), version: 2 }, error('unknown_version', 'settings_sync')],
    ['an unknown cat', settings('ragdoll'), error('malformed', 'settings_sync')],
    ['no payload', { version: 1, type: 'settings_sync' }, error('malformed', 'settings_sync')],
    ['no type', { version: 1, payload: {} }, error('malformed', '')],
    ['not an object', 'hello', error('malformed', '')],
    ['nothing', null, error('malformed', '')],
  ])('answers %s with bridge_error and keeps working', (_name, message, answer) => {
    const page = connect();

    page.receive(message);
    page.receive(settings('calico'));

    expect(page.sent.slice(1)).toEqual([answer]);
    expect(page.applied).toEqual([{ cat: 'calico' }]);
  });

  it.each([1, 2])('never answers a bridge_error of version %i, so two sides cannot loop', (version) => {
    const page = connect();

    page.receive({ ...error('unknown_type', 'desk_ready'), version });

    expect(page.sent).toHaveLength(1);
  });
});
