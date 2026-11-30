import { describe, expect, it } from "vitest";
import { dayEndText, dayRefusal, pageDay } from "@/features/accountValuation/valuationDay";

// 16:00 on 30 November 2026 in New Zealand; 2026-11-30 in UTC.
const now = new Date("2026-11-30T03:00:00Z");

describe("pageDay (VD2)", () => {
  it("is the date of the address", () => {
    expect(pageDay("2026-03-25", now)).toBe("2026-03-25");
  });

  it.each([null, "", "not-a-date", "2026-02-30", "2026-3-25", "2026-03-25T00:00"])(
    "is today (UTC) for %s",
    (value) => {
      expect(pageDay(value, now)).toBe("2026-11-30");
    },
  );

  it("is the UTC date while it is already tomorrow in New Zealand", () => {
    expect(pageDay(null, new Date("2026-11-30T23:30:00Z"))).toBe("2026-11-30");
  });
});

describe("dayEndText (VD3)", () => {
  it("is 00:00 UTC of the next date in local time", () => {
    expect(dayEndText("2026-03-25")).toBe("2026-03-26 13:00");
    expect(dayEndText("2026-06-12")).toBe("2026-06-13 12:00");
    expect(dayEndText("2026-11-30")).toBe("2026-12-01 13:00");
  });
});

describe("dayRefusal (VD3)", () => {
  it("asks for a day", () => {
    expect(dayRefusal("", now)).toBe("Choose a day.");
  });

  it("refuses a day after today (UTC)", () => {
    expect(dayRefusal("2026-12-01", now)).toBe(
      "Choose 2026-11-30 or earlier. Days are UTC days, and it is 2026-11-30 in UTC now.",
    );
  });

  it("takes today and a past day", () => {
    expect(dayRefusal("2026-11-30", now)).toBeNull();
    expect(dayRefusal("2026-03-25", now)).toBeNull();
  });
});
