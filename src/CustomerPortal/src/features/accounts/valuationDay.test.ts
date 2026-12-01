import { describe, expect, it } from "vitest";
import { dayEndText, dayRefusal, pageDay, readsStored } from "@/features/accounts/valuationDay";

// 16:00 on 30 November 2026 in New Zealand; 2026-11-30 in UTC.
const now = new Date("2026-11-30T03:00:00Z");

describe("the day of the Value on a day page (C54)", () => {
  it("is the date of the address, or today (UTC) for none or a value that is not a date", () => {
    expect(pageDay("2026-03-25", now)).toBe("2026-03-25");
    expect(pageDay(null, now)).toBe("2026-11-30");
    expect(pageDay("2026-02-30", now)).toBe("2026-11-30");
    expect(pageDay("soon", now)).toBe("2026-11-30");
  });

  it("ends at 00:00 UTC of the next date, in local time", () => {
    expect(dayEndText("2026-03-25")).toBe("2026-03-26 13:00");
    expect(dayEndText("2026-06-12")).toBe("2026-06-13 12:00");
  });

  it("asks for a day and refuses a day after today (UTC)", () => {
    expect(dayRefusal("", now)).toBe("Choose a day.");
    expect(dayRefusal("2026-12-01", now)).toBe(
      "Choose 2026-11-30 or earlier. Days are UTC days, and it is 2026-11-30 in UTC now.",
    );
    expect(dayRefusal("2026-11-30", now)).toBeNull();
  });

  it("reads a stored day of a Custodial account from the stored valuation, and every other day from the ledger", () => {
    const custodial = { custodyMode: "Custodial", valuedThrough: "2026-08-06" };
    expect(readsStored(custodial, "2026-08-06")).toBe(true);
    expect(readsStored(custodial, "2026-08-07")).toBe(false);
    expect(readsStored({ custodyMode: "Custodial", valuedThrough: null }, "2026-08-05")).toBe(false);
  });

  it("reads a stored day of an External account by the same rule (C54, stored days SD4)", () => {
    expect(readsStored({ custodyMode: "External", valuedThrough: "2026-03-31" }, "2026-03-20")).toBe(true);
    expect(readsStored({ custodyMode: "External", valuedThrough: "2026-03-31" }, "2026-04-01")).toBe(false);
    expect(readsStored({ custodyMode: "External", valuedThrough: null }, "2026-03-20")).toBe(false);
  });
});
