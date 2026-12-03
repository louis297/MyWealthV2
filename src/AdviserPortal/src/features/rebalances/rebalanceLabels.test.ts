import { describe, expect, it } from "vitest";
import { rebalanceStatusTone } from "@/features/rebalances/rebalanceLabels";

const request = { by: null, at: "2026-11-23T03:00:00Z", note: null };

describe("rebalanceStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Proposed", null, "attention"],
    ["Selling", null, "progress"],
    ["Buying", null, "progress"],
    ["Selling", request, "progress"],
    ["Buying", request, "progress"],
    ["Completed", null, "done"],
    ["Incomplete", null, "failed"],
    ["Failed", null, "failed"],
    ["NoChange", null, "neutral"],
    ["Cancelled", null, "neutral"],
    ["SomethingNew", null, "neutral"],
  ])("gives %s with the cancel request %o the tone %s", (status, cancelRequest, tone) => {
    expect(rebalanceStatusTone({ status, cancelRequest } as never)).toBe(tone);
  });
});
