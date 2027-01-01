import { describe, expect, it } from "vitest";
import { methodLabel, namesPricingError, reasonLabel, settlementMismatchSentence, statementLineStatusTone } from "@/features/statementLines/statementLineLabels";

describe("statementLineStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Unmatched", "attention"],
    ["Matched", "done"],
    ["Ignored", "neutral"],
    ["ReturnRequested", "progress"],
    ["ReturnSent", "progress"],
    ["Returned", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(statementLineStatusTone(status)).toBe(tone);
  });
});

describe("the words of the firm's payment for a pricing error (adviser-portal-fund-pricing-errors PE36)", () => {
  it.each([
    ["PE-7C1E44B09A3F", true],
    [" pe-7c1e44b09a3f", true],
    ["DS-0A1B2C3D4E5F", false],
    ["SPE-1", false],
    [null, false],
  ])("knows the reference %s of a firm compensation payment: %s", (reference, names) => {
    expect(namesPricingError(reference)).toBe(names);
  });

  it.each([
    ["PE-7C1E44B09A3F", "Names a pricing error and is not its payment", "Return it to the payer, or ignore it with a note."],
    ["DS-0A1B2C3D4E5F", "The amount is not that of the dealing settlement it names", "Return it to the payer, or ignore it with a note."],
    ["ORDER 12", "Does not match the trade settlement", "Return it to the broker, or ignore it with a note."],
  ])("says why a receipt with the reference %s was not matched, and what to do", (reference, words, sentence) => {
    expect(reasonLabel("SettlementMismatch", reference)).toBe(words);
    expect(settlementMismatchSentence(reference)).toBe(sentence);
  });

  it("names the method", () => {
    expect(methodLabel("PricingErrorPayment")).toBe("Firm's payment for a pricing error");
  });
});

it("names the method of the tax payment of a fund (adviser-portal-fund-tax FT38)", () => {
  expect(methodLabel("FundTaxPayment")).toBe("Tax payment of a fund");
});
