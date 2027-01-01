import { describe, expect, it } from "vitest";
import { quarterEndsNewestFirst } from "@/features/reports/quarterEnds";

describe("The quarter ends of the Limit Breach Report (adviser-portal-fund-limits FL28)", () => {
  it.each([
    ["a year", "2027-07-01", "2028-06-30", ["2028-06-30", "2028-03-31", "2027-12-31", "2027-09-30"]],
    ["a fund that starts on a quarter end", "2027-09-30", "2027-12-31", ["2027-12-31", "2027-09-30"]],
    ["the day before the next quarter end", "2027-10-01", "2028-03-30", ["2027-12-31"]],
    ["no quarter end", "2027-10-01", "2027-12-30", []],
    ["a last day before the first", "2028-02-01", "2027-12-31", []],
  ])("are those of %s", (_case, from, through, quarterEnds) => {
    expect(quarterEndsNewestFirst(from, through)).toEqual(quarterEnds);
  });
});
