import { describe, expect, it } from "vitest";
import { portfolioStatusTone } from "@/features/portfolios/portfoliosApi";

describe("portfolioStatusTone (adviser-portal-page-pass PP2)", () => {
  it("gives an active portfolio the tone done and an inactive one neutral", () => {
    expect(portfolioStatusTone(true)).toBe("done");
    expect(portfolioStatusTone(false)).toBe("neutral");
  });
});
