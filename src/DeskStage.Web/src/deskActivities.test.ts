import { describe, expect, it, vi } from 'vitest';
import { createActivities, type ActivityModule } from './deskActivities';

function open() {
  const log: string[] = [];
  let finish!: (module: ActivityModule) => void;
  let fail!: (error: Error) => void;
  const module: ActivityModule = {
    size: { width: 640, height: 520 },
    open: () => {
      log.push('open');
      return { pause: () => log.push('pause'), resume: () => log.push('resume'), close: () => log.push('close') };
    },
  };
  const load = () =>
    new Promise<ActivityModule>((resolve, reject) => {
      finish = resolve;
      fail = reject;
    });
  const activities = createActivities(
    { fishing: load },
    {} as HTMLElement,
    {
      activityChanged: (id, isOpen) => log.push(`${id} ${isOpen}`),
      requestResize: (width, height) => log.push(`${width}x${height}`),
    },
    (isBusy) => log.push(isBusy ? 'busy' : 'free'),
  );
  const settle = () => new Promise((resolve) => setTimeout(resolve));
  return { activities, log, module, settle, finish: () => finish(module), fail: () => fail(new Error('offline')) };
}

describe('activities', () => {
  it('opens a loaded chunk, asks for its size, pauses, resumes and closes it', async () => {
    const { activities, log, finish, settle } = open();

    activities.open('fishing');
    finish();
    await settle();
    activities.setPaused(true);
    activities.setPaused(true);
    activities.setPaused(false);
    activities.close();

    expect(log).toEqual(['free', 'busy', 'open', 'fishing true', '640x520', 'pause', 'resume', 'close', 'free']);
  });

  it('opens paused when a fullscreen app is already in front', async () => {
    const { activities, log, finish, settle } = open();

    activities.setPaused(true);
    activities.open('fishing');
    finish();
    await settle();

    expect(log).toContain('pause');
  });

  it('drops a chunk that arrives after the close, and never asks for room', async () => {
    const { activities, log, finish, settle } = open();

    activities.open('fishing');
    activities.close();
    finish();
    await settle();

    expect(log).toEqual(['free', 'busy', 'free']);
  });

  it('reports a chunk that fails to load, or one it does not know, without asking for room', async () => {
    vi.spyOn(console, 'warn').mockImplementation(() => {});
    const { activities, log, fail, settle } = open();

    activities.open('fishing');
    fail();
    await settle();
    activities.open('cafe');
    await settle();

    expect(log).toContain('fishing false');
    expect(log).toContain('cafe false');
    expect(log.some((entry) => entry.includes('x'))).toBe(false);
  });
});
