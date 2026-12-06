import { describe, expect, it } from "vitest";
import { formatReturn, returnToDate } from "@/shared/format/percent";

// adviser-portal-performance "Figures" and "The view Return": a return on a page, and the return to date of a day.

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

describe("returnToDate", () => {
  it.each([
    [1, 0],
    [1.0395823786, 3.9582],
    [1.0401565189, 4.0157],
    [1.0441702968, 4.417],
    [1.0000005, 0.0001],
    [0.9999995, -0.0001],
    [0.9876543211, -1.2346],
  ])("gives the index %d the return to date %d: (index − 1) × 100 to 4 decimals, half away from 0", (index, value) => {
    expect(returnToDate(index)).toBe(value);
  });
});
