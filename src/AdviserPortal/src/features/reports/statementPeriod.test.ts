import { describe, expect, it } from "vitest";
import { statementChoices, statementDates } from "@/features/reports/statementPeriod";

// customer-statement R33 (D120): what each choice of the statement form sends, with D the last final day.

describe("the period form of the Customer Statement (D120)", () => {
  it("offers the five choices in their order", () => {
    expect(statementChoices.map((choice) => choice.label)).toEqual([
      "Last quarter",
      "Last half year",
      "Last month",
      "Last year",
      "Choose dates",
    ]);
  });

  it.each([
    ["last-quarter", "2026-12-04", { from: "2026-07-01", to: "2026-09-30" }],
    ["last-half-year", "2026-12-04", { from: "2026-01-01", to: "2026-06-30" }],
    ["last-month", "2026-12-04", { from: "2026-11-01", to: "2026-11-30" }],
    ["last-year", "2026-12-04", { from: "2025-01-01", to: "2025-12-31" }],
    ["last-quarter", "2026-06-30", { from: "2026-04-01", to: "2026-06-30" }],
    ["last-half-year", "2026-06-30", { from: "2026-01-01", to: "2026-06-30" }],
    ["last-year", "2026-12-31", { from: "2026-01-01", to: "2026-12-31" }],
    ["choose-dates", "2026-12-04", {}],
  ] as const)("%s with D %s sends %o", (choice, lastFinal, dates) => {
    expect(statementDates(choice, lastFinal)).toEqual(dates);
  });
});
