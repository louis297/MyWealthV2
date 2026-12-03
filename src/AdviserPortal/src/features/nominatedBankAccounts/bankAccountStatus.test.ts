import { describe, expect, it } from "vitest";
import { bankAccountStatusTone } from "@/features/nominatedBankAccounts/nominatedBankAccountsApi";

describe("bankAccountStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Pending", "attention"],
    ["Verified", "done"],
    ["Rejected", "failed"],
    ["Removed", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(bankAccountStatusTone(status)).toBe(tone);
  });
});
