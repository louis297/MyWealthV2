import { describe, expect, it } from "vitest";
import { runStatusTone } from "@/features/bankReconciliations/bankReconciliationLabels";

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
