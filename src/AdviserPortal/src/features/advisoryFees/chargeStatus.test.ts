import { describe, expect, it } from "vitest";
import { chargeStatusTone, type ChargeStatus } from "@/features/advisoryFees/chargeStatus";

describe("chargeStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each<[ChargeStatus, string]>([
    ["Paid", "done"],
    ["Part paid", "progress"],
    ["Unpaid", "progress"],
    ["Waived", "neutral"],
    ["Part paid, rest waived", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(chargeStatusTone(status)).toBe(tone);
  });
});
