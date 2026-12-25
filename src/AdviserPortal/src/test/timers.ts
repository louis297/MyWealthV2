type Timers = Pick<typeof globalThis, "setTimeout" | "clearTimeout">;

export function endTimersWithTheFile(target: Timers): () => void {
  void target;
  return () => {};
}
