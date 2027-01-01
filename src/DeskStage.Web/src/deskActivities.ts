export interface Activity {
  pause(): void;
  resume(): void;
  close(): void;
}

// What the chunk of an activity exports: the window size it needs at 100% zoom, none for one that keeps the
// usual window, and how to open it.
export interface ActivityModule {
  size?: { width: number; height: number };
  open(container: HTMLElement): Activity;
}

type Loaders = Record<string, () => Promise<ActivityModule>>;

export function createActivities(
  loaders: Loaders,
  container: HTMLElement,
  host: {
    activityChanged(activity: string, open: boolean): void;
    requestResize(width: number, height: number): void;
  },
  onBusy: (isBusy: boolean) => void,
) {
  let current: Activity | undefined;
  let isPaused = false;
  // A load that was overtaken by a close or by another open is dropped when it arrives.
  let generation = 0;

  const close = () => {
    generation += 1;
    current?.close();
    current = undefined;
    onBusy(false);
  };

  return {
    close,
    open(id: string) {
      close();
      const wanted = generation;
      onBusy(true);
      const load = loaders[id] ?? (() => Promise.reject(new Error(`No activity ${id}.`)));
      load()
        .then((module) => {
          if (wanted !== generation) {
            return;
          }
          current = module.open(container);
          if (isPaused) {
            current.pause();
          }
          host.activityChanged(id, true);
          if (module.size) {
            host.requestResize(module.size.width, module.size.height);
          }
        })
        .catch((error: unknown) => {
          console.warn('The activity did not open.', error);
          if (wanted === generation) {
            close();
            host.activityChanged(id, false);
          }
        });
    },
    setPaused(paused: boolean) {
      if (paused !== isPaused) {
        isPaused = paused;
        current?.[paused ? 'pause' : 'resume']();
      }
    },
  };
}
