import { describe, expect, it } from "vitest";
import { isTaxYearClosed, reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";

describe("reportableTaxYears (fif-report R27)", () => {
  it("offers tax year Y from 2 April Y, in UTC, latest first, down to 2009", () => {
    expect(reportableTaxYears(new Date("2026-04-01T23:59:59Z"))[0]).toBe(2025);
    expect(reportableTaxYears(new Date("2026-04-02T00:00:00Z"))[0]).toBe(2026);
    expect(reportableTaxYears(new Date("2026-11-28T03:12:45Z"))).toHaveLength(18);
    expect(reportableTaxYears(new Date("2026-11-28T03:12:45Z")).at(-1)).toBe(2009);
  });

  it("offers nothing before 2 April 2009", () => {
    expect(reportableTaxYears(new Date("2009-04-01T12:00:00Z"))).toEqual([]);
    expect(reportableTaxYears(new Date("2009-04-02T00:00:00Z"))).toEqual([2009]);
  });

  it("labels a tax year with its dates", () => {
    expect(taxYearLabel(2026)).toBe("2026 (1 April 2025 to 31 March 2026)");
  });
});

describe("isTaxYearClosed (closed-tax-year R3; adviser-portal-closed-tax-year TY2)", () => {
  it.each([
    [null, false, false, false],
    ["2026-03-30", true, false, false],
    ["2026-03-31", true, true, false],
    ["2026-12-31", true, true, false],
  ])("with the close date %s: 2025 %s, 2026 %s, 2027 %s", (closedThrough, y2025, y2026, y2027) => {
    expect(isTaxYearClosed(2025, closedThrough)).toBe(y2025);
    expect(isTaxYearClosed(2026, closedThrough)).toBe(y2026);
    expect(isTaxYearClosed(2027, closedThrough)).toBe(y2027);
  });
});
