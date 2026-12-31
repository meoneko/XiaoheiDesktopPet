// Says which refreshes to draw, to draw `fps` a second on average at any refresh rate. Waiting a whole
// frame's time after each drawn one skips whole refreshes: 25 a second at 75 Hz, 16 to 23 at 32 Hz.
export function frameGate(fps: number) {
  const step = 1000 / fps;
  let due = 0;
  return (now: number, force: boolean): boolean => {
    // A millisecond early counts, as refreshes do not arrive on the exact time.
    if (!force && now < due - 1) return false;
    // The next one is counted from when this one was due, not from when it was drawn.
    due = Math.min(Math.max(due + step, now), now + step);
    return true;
  };
}
