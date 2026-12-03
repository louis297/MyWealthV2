import { describe, expect, it } from "vitest";
import { adjustmentStatusTone } from "@/features/adjustmentRequests/adjustmentRequestLabels";

describe("adjustmentStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Requested", "attention"],
    ["Approved", "done"],
    ["Rejected", "failed"],
    ["Cancelled", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(adjustmentStatusTone(status)).toBe(tone);
  });
});
