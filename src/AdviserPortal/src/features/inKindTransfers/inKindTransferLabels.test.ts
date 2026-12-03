import { describe, expect, it } from "vitest";
import { transferStatusTone } from "@/features/inKindTransfers/inKindTransferLabels";

describe("transferStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Requested", "attention"],
    ["Approved", "progress"],
    ["Sent", "progress"],
    ["Completed", "done"],
    ["Rejected", "failed"],
    ["Failed", "failed"],
    ["Cancelled", "neutral"],
    ["SetAside", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(transferStatusTone(status)).toBe(tone);
  });
});
