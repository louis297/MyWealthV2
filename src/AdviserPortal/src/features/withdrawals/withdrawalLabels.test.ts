import { describe, expect, it } from "vitest";
import { withdrawalStatusTone } from "@/features/withdrawals/withdrawalLabels";

describe("withdrawalStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Requested", "attention"],
    ["Approved", "progress"],
    ["Sent", "progress"],
    ["Paid", "done"],
    ["Rejected", "failed"],
    ["Failed", "failed"],
    ["Returned", "failed"],
    ["Cancelled", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(withdrawalStatusTone(status)).toBe(tone);
  });
});
