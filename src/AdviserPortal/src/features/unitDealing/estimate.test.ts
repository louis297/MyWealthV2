import { describe, expect, it } from "vitest";
import { moneyFor, unitsFor } from "@/features/unitDealing/estimate";

// adviser-portal-fund-dealing point 3: an estimate is cut, never rounded up, and has no float drift.
describe("the estimate of a dealing instruction", () => {
  it.each([
    [1000, 1.0432, 4, 958.5889],
    [0.3, 0.1, 4, 3],
    [1000, 3, 0, 333],
    [100, 1.1, 8, 90.90909090],
    [0.01, 250, 4, 0],
  ])("cuts %d at %d to %d decimals of units", (amount, price, decimals, units) => {
    expect(unitsFor(amount, price, decimals)).toBe(units);
  });

  it.each([
    [958.5889, 1.0432, 2, 999.99],
    [3, 0.1, 2, 0.3],
    [1.005, 1000, 2, 1005],
    [150.5, 1.0432, 0, 157],
  ])("cuts the money of %d units at %d to %d decimals", (units, price, decimals, money) => {
    expect(moneyFor(units, price, decimals)).toBe(money);
  });
});
