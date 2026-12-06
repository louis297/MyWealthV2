import { describe, expect, it } from "vitest";
import { formatReturn } from "@/shared/format/percent";

// customer-portal-performance "Dates, amounts and words": a return on a page.

describe("formatReturn", () => {
  it.each([
    [4.3945, "+4.39%"],
    [4.4521, "+4.45%"],
    [-0.405, "-0.41%"],
    [4.445, "+4.45%"],
    [-4.445, "-4.45%"],
    [0.004, "0.00%"],
    [-0.004, "0.00%"],
    [0, "0.00%"],
    [12.5, "+12.50%"],
    [1234.5678, "+1,234.57%"],
  ])("writes %d as %s: a sign, two decimals rounded half away from 0", (value, text) => {
    expect(formatReturn(value)).toBe(text);
  });
});
