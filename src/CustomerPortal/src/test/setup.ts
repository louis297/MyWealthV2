import { cleanup, configure } from "@testing-library/react";
import { afterAll, afterEach } from "vitest";
import "@testing-library/jest-dom/vitest";
import { endTimersWithTheFile } from "@/test/timers";

// A busy machine or a CI runner can need more than the default second to show what a test waits for.
configure({ asyncUtilTimeout: 5000 });

const endTimers = endTimersWithTheFile(globalThis);

afterEach(() => {
  cleanup();
});

// The hooks of a file run before this one, which was added first.
afterAll(() => {
  endTimers();
});
