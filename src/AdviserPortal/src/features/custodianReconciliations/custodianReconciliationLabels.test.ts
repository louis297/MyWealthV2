import { describe, expect, it } from "vitest";
import { custodianRunStatusTone } from "@/features/custodianReconciliations/custodianReconciliationLabels";

describe("custodianRunStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Agreed", "done"],
    ["Breaks", "attention"],
    ["NoPositions", "progress"],
    ["SomethingNew", "neutral"],
  ])("gives a run %s the tone %s", (status, tone) => {
    expect(custodianRunStatusTone({ status })).toBe(tone);
  });
});
