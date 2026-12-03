import { describe, expect, it } from "vitest";
import { formatShare, shareFraction } from "@/shared/format/share";

describe("formatShare (work first WF10)", () => {
  it("writes the share of the worked example with one decimal", () => {
    expect(formatShare(6000, 8645.6)).toBe("69.4%");
    expect(formatShare(1385.6, 8645.6)).toBe("16.0%");
    expect(formatShare(1260, 8645.6)).toBe("14.6%");
  });

  it("rounds half away from 0", () => {
    expect(formatShare(0.15, 100)).toBe("0.2%");
    expect(formatShare(0.25, 100)).toBe("0.3%");
    expect(formatShare(1.005, 100)).toBe("1.0%");
    expect(formatShare(1.05, 100)).toBe("1.1%");
    expect(formatShare(-0.25, 100)).toBe("-0.3%");
    expect(formatShare(2.675, 10)).toBe("26.8%");
  });

  it("writes the whole and none", () => {
    expect(formatShare(6000, 6000)).toBe("100.0%");
    expect(formatShare(0, 6000)).toBe("0.0%");
  });

  it("writes <0.1% for a share above 0 that rounds to 0.0", () => {
    expect(formatShare(0.04, 100)).toBe("<0.1%");
    expect(formatShare(1, 1000000000)).toBe("<0.1%");
    expect(formatShare(0.05, 100)).toBe("0.1%");
  });

  it("gives no share when the total is 0 or below", () => {
    expect(formatShare(10, 0)).toBeNull();
    expect(formatShare(10, -5)).toBeNull();
  });
});

describe("shareFraction", () => {
  it("is the value over the total, kept between 0 and 1", () => {
    expect(shareFraction(1, 4)).toBe(0.25);
    expect(shareFraction(-1, 4)).toBe(0);
    expect(shareFraction(5, 4)).toBe(1);
    expect(shareFraction(1, 0)).toBe(0);
  });
});
