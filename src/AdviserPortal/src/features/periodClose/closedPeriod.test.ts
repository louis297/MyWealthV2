import { describe, expect, it } from "vitest";
import { changeKind, opensAt } from "@/features/periodClose/closedPeriod";

describe("closedPeriod", () => {
  it("opens at 00:00 UTC of the day after the close date", () => {
    expect(opensAt("2026-03-31")).toBe("2026-04-01T00:00:00Z");
    expect(opensAt("2026-12-31")).toBe("2027-01-01T00:00:00Z");
    expect(opensAt("2028-02-28")).toBe("2028-02-29T00:00:00Z");
  });

  it.each([
    [null, "2026-03-31", "Close"],
    ["2026-02-28", "2026-03-31", "Close"],
    ["2026-03-31", "2026-02-28", "Reopen"],
    ["2026-03-31", null, "Reopen"],
    ["2026-03-31", "2026-03-31", null],
    [null, null, null],
  ] as const)("works out the kind from %s to %s (period-close R8)", (current, typed, kind) => {
    expect(changeKind(current, typed)).toBe(kind);
  });
});
