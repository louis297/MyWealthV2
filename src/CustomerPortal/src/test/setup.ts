import { cleanup } from "@testing-library/react";
import { afterAll, afterEach } from "vitest";
import "@testing-library/jest-dom/vitest";
import { endTimersWithTheFile } from "@/test/timers";

const endTimers = endTimersWithTheFile(globalThis);

afterEach(() => {
  cleanup();
});

// The hooks of a file run before this one, which was added first.
afterAll(() => {
  endTimers();
});
