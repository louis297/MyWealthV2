import { describe, expect, it } from "vitest";
import { releasedFileName } from "@/features/fundUpdates/releasedFundUpdate";

describe("The file of a released fund update (adviser-portal-fund-update UP7)", () => {
  it.each([
    ["NBF", "fund-update-NBF-2028-03-31.pdf"],
    // fund-update R43: the symbol without any character that is no letter and no digit.
    ["N.B F-1", "fund-update-NBF1-2028-03-31.pdf"],
    // A Closed fund, whose symbol the page does not know.
    [null, "fund-update-2028-03-31.pdf"],
  ])("with the symbol %s is %s", (symbol, name) => {
    expect(releasedFileName(symbol, "2028-03-31")).toBe(name);
  });
});
