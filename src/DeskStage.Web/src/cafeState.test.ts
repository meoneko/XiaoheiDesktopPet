import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { rollCafeDay } from '../kurocat/src/catCafeTypes';
import { LOG_LENGTH, toSection, toState } from './cafeState';

const saved = {
  date: '2026-12-31',
  today: 2,
  total: 9,
  drinks: { paw_latte: 3 },
  log: [{ drinkId: 'paw_latte', time: '10:32' }],
  tray: ['boba_milk', null, null],
  choice: 'kuro_matcha',
  ambient: 'fire',
};

describe('cafe state', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(new Date(2026, 11, 31, 23, 0));
  });
  afterEach(() => vi.useRealTimers());

  it('gives back what was saved', () => {
    expect(toSection(toState(saved))).toEqual(saved);
  });

  it('starts the counts of the day over after a restart on a later day, and keeps the rest', () => {
    vi.setSystemTime(new Date(2027, 0, 1, 0, 5));

    const section = toSection(toState(saved));

    expect(section).toEqual({ ...saved, date: '2027-01-01', today: 0, log: [] });
  });

  it('starts them over when midnight passes while the cafe is open', () => {
    const state = toState(saved);
    expect(rollCafeDay(state)).toBe(false);

    vi.setSystemTime(new Date(2027, 0, 1, 0, 0, 1));

    expect(rollCafeDay(state)).toBe(true);
    expect(state.todayCups).toBe(0);
    expect(state.totalCups).toBe(9);
  });

  it('opens a new cafe from the empty section, and drops what it does not know', () => {
    expect(toState({}).traySlots).toEqual([null, null, null]);
    const log = Array.from({ length: LOG_LENGTH + 5 }, () => ({ drinkId: 'paw_latte', time: '10:00' }));
    const state = toState({ ...saved, log, choice: 'whisky', tray: ['whisky'], drinks: { whisky: 4 } });

    expect(state.todayLog).toHaveLength(LOG_LENGTH);
    expect(state.selectedDrinkId).toBe('auto');
    expect(state.traySlots).toEqual([null, null, null]);
    expect(state.drinkCounts).toEqual({});
  });
});
