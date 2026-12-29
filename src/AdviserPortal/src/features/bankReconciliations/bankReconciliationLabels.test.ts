import { describe, expect, it } from "vitest";
import { kindLabel, runStatusTone } from "@/features/bankReconciliations/bankReconciliationLabels";

describe("runStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Agreed", "done"],
    ["Breaks", "attention"],
    ["NoBankBalance", "progress"],
    ["SomethingNew", "neutral"],
  ])("gives a run %s the tone %s", (status, tone) => {
    expect(runStatusTone({ status })).toBe(tone);
  });

  it("gives an account with no run the tone neutral", () => {
    expect(runStatusTone(null)).toBe("neutral");
  });
});

describe("the words of an item of a run (adviser-portal-fund-pricing-errors PE36)", () => {
  it("names the units dealt and the compensation credited whose money has not moved", () => {
    expect(kindLabel("UnitDealingUnsettled")).toBe("Units dealt or compensation credited, money not yet moved");
  });
});
