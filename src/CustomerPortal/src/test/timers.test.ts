import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { endTimersWithTheFile } from "@/test/timers";

describe("the timers of a test file", () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  function timers() {
    const target = { setTimeout: globalThis.setTimeout, clearTimeout: globalThis.clearTimeout };
    return { target, end: endTimersWithTheFile(target) };
  }

  it("fire while the file runs, with their arguments", () => {
    const { target } = timers();
    const fired = vi.fn();

    target.setTimeout(fired, 500, "a", 2);
    vi.advanceTimersByTime(500);

    expect(fired).toHaveBeenCalledExactlyOnceWith("a", 2);
  });

  it("do not fire once the file is over", () => {
    const { target, end } = timers();
    const fired = vi.fn();

    target.setTimeout(fired, 500);
    end();
    vi.advanceTimersByTime(1000);

    expect(fired).not.toHaveBeenCalled();
  });

  it("are not started by what still runs after the file", () => {
    const { target, end } = timers();
    const fired = vi.fn();

    end();
    target.setTimeout(fired, 100);
    vi.advanceTimersByTime(1000);

    expect(fired).not.toHaveBeenCalled();
  });
});
