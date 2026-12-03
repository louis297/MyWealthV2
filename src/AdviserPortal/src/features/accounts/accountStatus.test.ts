import { describe, expect, it } from "vitest";
import { accountStatusTone } from "@/features/accounts/accountStatus";

describe("accountStatusTone (adviser-portal-page-pass PP2)", () => {
  it.each([
    ["Open", "done"],
    ["Closed", "neutral"],
    ["SomethingNew", "neutral"],
  ])("gives %s the tone %s", (status, tone) => {
    expect(accountStatusTone(status)).toBe(tone);
  });
});
