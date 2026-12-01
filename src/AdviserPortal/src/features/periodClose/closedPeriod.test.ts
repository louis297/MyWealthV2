import { describe, expect, it } from "vitest";
import { changeKind, nextValuationRun, opensAt } from "@/features/periodClose/closedPeriod";
import { formatInstant } from "@/shared/time/instant";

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

describe("nextValuationRun (stored days SD10)", () => {
  it("is 13:00 UTC of the same day before 13:00 UTC, shown in local time", () => {
    const next = nextValuationRun(new Date("2026-04-10T10:00:00Z"));
    expect(new Date(next).toISOString()).toBe("2026-04-10T13:00:00.000Z");
    expect(formatInstant(next)).toBe("2026-04-11 01:00");
  });

  it("is that same instant at 13:00 UTC exactly", () => {
    expect(new Date(nextValuationRun(new Date("2026-04-10T13:00:00Z"))).toISOString()).toBe("2026-04-10T13:00:00.000Z");
  });

  it("is 13:00 UTC of the next day after 13:00 UTC", () => {
    expect(new Date(nextValuationRun(new Date("2026-04-10T13:00:01Z"))).toISOString()).toBe("2026-04-11T13:00:00.000Z");
    expect(formatInstant(nextValuationRun(new Date("2026-05-08T10:30:00Z")))).toBe("2026-05-09 01:00");
  });
});
