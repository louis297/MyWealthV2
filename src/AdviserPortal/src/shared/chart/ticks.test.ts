import { describe, expect, it } from "vitest";
import { dayNumber, moneyTickLabels, percentTickLabels, timeTicks, valueAxis } from "@/shared/chart/ticks";

// adviser-portal-chart-look "Ticks": the worked cases, as the spec writes them (CH2, CH4).

const span = (low: number, high: number) => [{ value: low }, { value: high }];

describe("the value axis (CH2)", () => {
  it.each([
    ["462,127.52 to 528,935.85", span(462127.52, 528935.85), 20000, "460K, 480K, 500K, 520K, 540K"],
    [
      "462,127.52 to 528,935.85, and 371,902.10 on an incomplete day",
      [...span(462127.52, 528935.85), { value: 371902.1, incomplete: true }],
      20000,
      "460K, 480K, 500K, 520K, 540K",
    ],
    ["34,750.72 to 56,067.91", span(34750.72, 56067.91), 10000, "30K, 40K, 50K, 60K"],
    ["1,180,500 to 2,463,000", span(1180500, 2463000), 500000, "1.0M, 1.5M, 2.0M, 2.5M"],
    ["39,300,000 to 40,200,000", span(39300000, 40200000), 250000, "39.25M, 39.50M, 39.75M, 40.00M, 40.25M"],
    ["1,000,000 to 1,090,000", span(1000000, 1090000), 25000, "1,000K, 1,025K, 1,050K, 1,075K, 1,100K"],
    ["812.40 to 1,033.90", span(812.4, 1033.9), 100, "800, 900, 1,000, 1,100"],
    ["500,000 every day", span(500000, 500000), 2500, "495.0K, 497.5K, 500.0K, 502.5K, 505.0K"],
    ["99,800 to 100,300", span(99800, 100300), 1000, "99K, 100K, 101K, 102K"],
  ])("labels a chart of money from %s", (_, points, step, labels) => {
    const axis = valueAxis(points, false);
    expect(axis.step).toBe(step);
    expect(moneyTickLabels(axis).join(", ")).toBe(labels);
  });

  it("counts an incomplete day when the chart has fewer than two complete days", () => {
    const axis = valueAxis([{ value: 371902.1, incomplete: true }, { value: 528935.85 }], false);
    expect(moneyTickLabels(axis).join(", ")).toBe("350K, 400K, 450K, 500K, 550K");
  });

  it("gives one tick, 0, when every value is 0", () => {
    const axis = valueAxis(span(0, 0), false);
    expect(axis.ticks).toEqual([0]);
    expect(moneyTickLabels(axis)).toEqual(["0"]);
  });

  it("includes 0 for values on both sides of it", () => {
    const axis = valueAxis(span(-1200, 3400), true);
    expect(axis.step).toBe(2000);
    expect(moneyTickLabels(axis).join(", ")).toBe("-2,000, 0, 2,000, 4,000");
  });

  it.each([
    [-3.4, 4.9, 2.5, "-5.0%, -2.5%, 0.0%, +2.5%, +5.0%"],
    [0.21, 0.87, 0.25, "0.00%, +0.25%, +0.50%, +0.75%, +1.00%"],
    [-0.8, 2.6, 1, "-1%, 0%, +1%, +2%, +3%"],
  ])("labels a return from %s% to %s%, with 0", (low, high, step, labels) => {
    const axis = valueAxis(span(low, high), true);
    expect(axis.step).toBe(step);
    expect(percentTickLabels(axis).join(", ")).toBe(labels);
  });
});

describe("the time axis (CH4)", () => {
  // A plot that is the given width from its first day to its last, with 36 px at its left and 12 px at its right.
  function labels(first: string, last: string, width: number) {
    const start = dayNumber(first);
    const days = dayNumber(last) - start;
    const x = (date: string) => (days === 0 ? 36 + width / 2 : 36 + ((dayNumber(date) - start) / days) * width);
    return timeTicks(first, last, x, 36 + width + 12);
  }

  it.each([
    ["2026-09-05", "2026-12-03", 1000, ["1 Oct 2026", "1 Nov", "1 Dec"]],
    ["2025-12-04", "2026-12-03", 1000, ["1 Jan 2026", "1 Apr", "1 Jul", "1 Oct"]],
    ["2026-11-04", "2026-12-03", 1000, ["9 Nov 2026", "16 Nov", "23 Nov", "30 Nov"]],
    ["2026-10-20", "2026-12-03", 240, ["26 Oct 2026", "9 Nov", "23 Nov"]],
    ["2026-10-15", "2026-11-30", 1000, ["15 Oct 2026", "30 Nov"]],
    ["2026-12-01", "2026-12-03", 1000, ["1 Dec 2026", "3 Dec"]],
    ["2026-12-03", "2026-12-03", 1000, ["3 Dec 2026"]],
  ])("labels %s to %s at %i px", (first, last, width, expected) => {
    expect(labels(first, last, width).map((tick) => tick.label)).toEqual(expected);
  });

  it("keeps the first and the last day inside the plot when they are the ticks", () => {
    expect(labels("2026-12-01", "2026-12-03", 1000).map((tick) => [tick.date, tick.anchor])).toEqual([
      ["2026-12-01", "start"],
      ["2026-12-03", "end"],
    ]);
  });

  it("centres each label on its tick otherwise", () => {
    const ticks = labels("2026-09-05", "2026-12-03", 1000);
    expect(ticks.map((tick) => [tick.date, tick.anchor])).toEqual([
      ["2026-10-01", "middle"],
      ["2026-11-01", "middle"],
      ["2026-12-01", "middle"],
    ]);
  });
});
