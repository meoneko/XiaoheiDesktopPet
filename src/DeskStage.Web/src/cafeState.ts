import type { KuroCatEngine3D } from '../kurocat/src/catEngine3d';
import {
  CAFE_DRINKS,
  createDefaultCafeState,
  rollCafeDay,
  type CafeDrinkId,
  type CafePersistedState,
  type CafeServedEntry,
} from '../kurocat/src/catCafeTypes';
import type { SectionData } from './progressSection';

// What the page hands the cat café, and what the café wants to hear about.
export interface CafeDesk {
  engine: KuroCatEngine3D;
  load(): void;
  save(data: SectionData): void;
  // The effects channel, 0 when muted or not yet told.
  sound(): number;
  headItem(): string | null;
  exit(): void;
  listener?: {
    progress(data: SectionData): void;
    sound(): void;
    outfit(): void;
    // One counted key. Which key is never said.
    typed(): void;
  };
}

// As many cups as the log keeps; the host refuses a longer one.
export const LOG_LENGTH = 24;

const toCount = (value: unknown) =>
  typeof value === 'number' && Number.isFinite(value) && value > 0 ? Math.floor(value) : 0;

const isDrink = (id: unknown): id is CafeDrinkId => CAFE_DRINKS.some((drink) => drink.id === id);

// The section as saved, or a fresh café for the empty one. The counts of an earlier day are not of today.
export function toState(data: SectionData): CafePersistedState {
  const state = createDefaultCafeState();
  if (typeof data.date === 'string') {
    state.todayDate = data.date;
  }
  state.todayCups = toCount(data.today);
  state.totalCups = toCount(data.total);
  const counts = (data.drinks ?? {}) as Record<string, unknown>;
  for (const { id } of CAFE_DRINKS) {
    if (toCount(counts[id]) > 0) {
      state.drinkCounts[id] = toCount(counts[id]);
    }
  }
  const log = Array.isArray(data.log) ? (data.log as CafeServedEntry[]) : [];
  state.todayLog = log.filter((entry) => isDrink(entry?.drinkId)).slice(0, LOG_LENGTH);
  const tray = Array.isArray(data.tray) ? data.tray : [];
  state.traySlots = state.traySlots.map((_, index) => (isDrink(tray[index]) ? tray[index] : null));
  state.selectedDrinkId = isDrink(data.choice) ? data.choice : 'auto';
  const ambient = data.ambient;
  state.ambientMode = ambient === 'rain' || ambient === 'purr' || ambient === 'fire' ? ambient : 'off';
  rollCafeDay(state);
  return state;
}

export const toSection = (state: CafePersistedState): SectionData => ({
  date: state.todayDate,
  today: state.todayCups,
  total: state.totalCups,
  drinks: { ...state.drinkCounts },
  log: state.todayLog.slice(0, LOG_LENGTH).map(({ drinkId, time }) => ({ drinkId, time })),
  tray: [...state.traySlots],
  choice: state.selectedDrinkId,
  ambient: state.ambientMode,
});
