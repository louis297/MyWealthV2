import { describe, expect, it } from "vitest";
import { formatShare, shareFraction } from "@/shared/format/share";

// customer-portal-look, "Amounts": a share with one decimal, rounded half away from 0.

describe("formatShare", () => {
  it("writes the shares of the worked example", () => {
    expect(formatShare(7600, 10000)).toBe("76.0%");
    expect(formatShare(2400, 10000)).toBe("24.0%");
  });

  it("rounds half away from 0", () => {
    expect(formatShare(0.15, 100)).toBe("0.2%");
    expect(formatShare(0.25, 100)).toBe("0.3%");
    expect(formatShare(1.05, 100)).toBe("1.1%");
    expect(formatShare(-0.25, 100)).toBe("-0.3%");
    expect(formatShare(2.675, 10)).toBe("26.8%");
  });

  it("writes <0.1% for a share above 0 that rounds to 0.0", () => {
    expect(formatShare(0.04, 100)).toBe("<0.1%");
    expect(formatShare(0.05, 100)).toBe("0.1%");
    expect(formatShare(0, 100)).toBe("0.0%");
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
