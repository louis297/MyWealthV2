type Timers = Pick<typeof globalThis, "setTimeout" | "clearTimeout">;

/**
 * Makes the timeouts of `target` end when the returned function is called, and starts none after it.
 *
 * A browser ends the timers of a window when the window is closed. Vitest closes the jsdom window at the end of a test file
 * but keeps Node's `setTimeout`, so a timer of the file can still fire. RTK Query leaves one for half a second after the last
 * component unmounts: it asked the closed window for an animation frame, and the run failed with an unhandled
 * "Cannot read properties of null (reading '_location')" while every test passed.
 */
export function endTimersWithTheFile(target: Timers): () => void {
  const start = target.setTimeout;
  const pending = new Set<ReturnType<typeof setTimeout>>();
  let over = false;

  target.setTimeout = ((handler: (...args: unknown[]) => void, delay?: number, ...args: unknown[]) => {
    const timer = start(handler, delay, ...args);
    if (over) {
      target.clearTimeout(timer);
    } else {
      pending.add(timer);
    }

    return timer;
  }) as typeof setTimeout;

  return () => {
    over = true;
    pending.forEach((timer) => target.clearTimeout(timer));
    pending.clear();
  };
}
