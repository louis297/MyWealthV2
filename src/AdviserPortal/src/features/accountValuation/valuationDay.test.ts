import { describe, expect, it } from "vitest";
import { dayEndText, dayRefusal, faultNote, notValuedReason, pageDay, unvaluedSentence, whichRead } from "@/features/accountValuation/valuationDay";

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

describe("whichRead (VD4)", () => {
  const custodial = { custodyMode: "Custodial", valuedThrough: "2026-08-06" };

  it("reads the stored valuation of a stored day of a Custodial account", () => {
    expect(whichRead(custodial, "2026-08-05", false)).toBe("stored");
    expect(whichRead(custodial, "2026-08-06", false)).toBe("stored");
  });

  it("reads the ledger after the valued-through date, with read=ledger, or with no valued-through date", () => {
    expect(whichRead(custodial, "2026-08-07", false)).toBe("ledger");
    expect(whichRead(custodial, "2026-08-05", true)).toBe("ledger");
    expect(whichRead({ custodyMode: "Custodial", valuedThrough: null }, "2026-08-05", false)).toBe("ledger");
  });

  it("reads an External account by the same rule, from its valued-through date (stored days SD4)", () => {
    const external = { custodyMode: "External", valuedThrough: "2026-03-31" };
    expect(whichRead(external, "2026-03-20", false)).toBe("stored");
    expect(whichRead(external, "2026-03-31", false)).toBe("stored");
    expect(whichRead(external, "2026-04-01", false)).toBe("ledger");
    expect(whichRead(external, "2026-03-20", true)).toBe("ledger");
    expect(whichRead({ custodyMode: "External", valuedThrough: null }, "2026-03-20", false)).toBe("ledger");
  });
});

describe("unvaluedSentence (VD8)", () => {
  it("is singular for one holding and plural for more", () => {
    expect(unvaluedSentence(1)).toBe("1 holding is not valued. Holdings and Total leave it out.");
    expect(unvaluedSentence(3)).toBe("3 holdings are not valued. Holdings and Total leave them out.");
  });
});

describe("notValuedReason (VD10)", () => {
  it.each([
    ["NoPrice", "No price on or before this day."],
    ["StalePrice", "The latest price is more than 4 days old."],
    ["PriceBeforeCorporateAction", "The latest price is from before a share split or bonus issue that the quantity already follows."],
    ["NegativeQuantity", "The quantity is below 0 on this day."],
    ["NoRate", "No USD to NZD exchange rate on or before this day."],
    ["StaleRate", "The latest exchange rate is more than 4 days old."],
    ["Halted", "Halted"],
  ])("gives the reason of %s", (status, reason) => {
    expect(notValuedReason(status, "USD", "NZD")).toBe(reason);
  });
});

describe("faultNote (VD12)", () => {
  it("names the symbols with commas", () => {
    expect(faultNote(["SSS"])).toBe(
      "The cost of SSS is not known: the history of the holding cannot be followed in date order. Ask the platform team to run the ledger check.",
    );
    expect(faultNote(["SSS", "TTT"])).toBe(
      "The cost of SSS, TTT is not known: the history of the holding cannot be followed in date order. Ask the platform team to run the ledger check.",
    );
  });
});
