import { describe, expect, it } from "vitest";
import { periodChoices, periodDates, periodLine } from "@/features/reports/performancePeriod";

// performance-report R38 (C88): what each choice of the period form sends, with D the last final day, as D116.

describe("the period form of the Performance Report (D116)", () => {
  it("offers the six choices in their order", () => {
    expect(periodChoices.map((choice) => choice.label)).toEqual([
      "Last 12 months",
      "This year so far",
      "Last month",
      "Last quarter",
      "Since the first day",
      "Choose dates",
    ]);
  });

  it.each([
    ["last-12-months", "2026-12-04", { from: "2025-12-05" }],
    ["this-year", "2026-12-04", { from: "2026-01-01" }],
    ["last-month", "2026-12-04", { from: "2026-11-01", to: "2026-11-30" }],
    ["last-quarter", "2026-12-04", { from: "2026-07-01", to: "2026-09-30" }],
    ["since-first-day", "2026-12-04", {}],
    ["last-month", "2026-03-31", { from: "2026-03-01", to: "2026-03-31" }],
    ["last-quarter", "2026-03-31", { from: "2026-01-01", to: "2026-03-31" }],
    ["last-quarter", "2026-03-30", { from: "2025-10-01", to: "2025-12-31" }],
    ["last-month", "2026-01-15", { from: "2025-12-01", to: "2025-12-31" }],
    ["last-12-months", "2024-02-29", { from: "2023-03-01" }],
    ["this-year", "2027-01-01", { from: "2027-01-01" }],
  ] as const)("%s with D %s sends %o", (choice, lastFinal, dates) => {
    expect(periodDates(choice, lastFinal)).toEqual(dates);
  });

  it.each([
    [{ from: "2026-11-01", to: "2026-11-30" }, "2026-11-01 to 2026-11-30"],
    [{ from: "2025-12-05" }, "2025-12-05 to the last valued day"],
    [{}, "The first valued day to the last valued day"],
  ])("reads the line of %o", (dates, line) => {
    expect(periodLine(dates)).toBe(line);
  });
});
