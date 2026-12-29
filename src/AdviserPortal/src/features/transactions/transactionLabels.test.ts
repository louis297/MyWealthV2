import { describe, expect, it } from "vitest";
import { typeLabel } from "@/features/ledgerCheck/ledgerText";
import { sourceLabel, transactionTypeLabel } from "@/features/transactions/ReverseTransactionButton";

describe("the words of a deal in units (adviser-portal-fund-dealing UD25)", () => {
  it.each([
    ["UnitIssue", "Units issued"],
    ["UnitCancellation", "Units cancelled"],
    // adviser-portal-fund-pricing-errors PE32.
    ["UnitCompensation", "Compensation for a pricing error"],
    ["Buy", "Buy"],
  ])("names the type %s, also in the ledger check", (type, words) => {
    expect(transactionTypeLabel({ type })).toBe(words);
    expect(typeLabel(type)).toBe(words);
  });

  it.each([
    ["DealingInstruction", "Application or redemption"],
    ["DealingSettlement", "Dealing settlement"],
    ["PricingErrorCompensation", "Pricing error compensation"],
    ["PricingErrorPayment", "Firm's payment for a pricing error"],
  ])("names the source %s", (kind, words) => {
    expect(sourceLabel(kind)).toBe(words);
  });
});
