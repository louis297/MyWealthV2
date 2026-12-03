import { describe, expect, it } from "vitest";
import { tradeSettlementStatusTone } from "@/features/tradeSettlements/tradeSettlementLabels";

describe("tradeSettlementStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["AwaitingPayment", "progress"],
    ["AwaitingReceipt", "progress"],
    ["PaymentFailed", "attention"],
    ["Disputed", "attention"],
    ["Completed", "done"],
    ["SetAside", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(tradeSettlementStatusTone(status)).toBe(tone);
  });
});
