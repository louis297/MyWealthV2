import { describe, expect, it } from "vitest";
import { periodChoices, periodFrom } from "@/features/performance/periods";

// customer-portal-performance "The period" (C89, C92): four periods counted back from the last valued day D, with no `to`.

describe("periodFrom", () => {
  it("offers 90 days, This year, 1 year and Since the first day, in this order", () => {
    expect(periodChoices).toEqual(["90 days", "This year", "1 year", "Since the first day"]);
  });

  it.each([
    ["90 days", "2026-09-05"],
    ["This year", "2026-01-01"],
    ["1 year", "2025-12-04"],
    ["Since the first day", undefined],
  ] as const)("sends for %s, with D 2026-12-03, from %s", (choice, from) => {
    expect(periodFrom(choice, "2026-12-03")).toBe(from);
  });

  it.each([
    ["90 days", "2023-12-02"],
    ["This year", "2024-01-01"],
    ["1 year", "2023-03-01"],
    ["Since the first day", undefined],
  ] as const)("sends for %s, with D 2024-02-29, from %s", (choice, from) => {
    expect(periodFrom(choice, "2024-02-29")).toBe(from);
  });
});
