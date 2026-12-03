import { describe, expect, it } from "vitest";
import { interestRateStateTone } from "@/features/interest/interestText";

describe("interestRateStateTone (adviser-portal-page-pass PP2)", () => {
  it("gives a rate in effect the tone done and one that starts later progress", () => {
    expect(interestRateStateTone(true)).toBe("done");
    expect(interestRateStateTone(false)).toBe("progress");
  });
});
