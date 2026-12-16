import { describe, expect, it } from "vitest";
import { fromCron, fromPeriodCron, humaniseCron, toCron, toPeriodCron } from "@/features/reports/cron";

describe("cron presets", () => {
  it("maps daily, weekly, and monthly times to five-field expressions", () => {
    expect(toCron("daily", "09:00")).toBe("0 9 * * *");
    expect(toCron("weekly", "09:00")).toBe("0 9 * * 1");
    expect(toCron("monthly", "09:30")).toBe("30 9 1 * *");
  });

  it("humanises the three presets and leaves other expressions unchanged", () => {
    expect(humaniseCron("0 9 * * *")).toBe("every day at 09:00");
    expect(humaniseCron("0 9 * * 1")).toBe("every Monday at 09:00");
    expect(humaniseCron("30 9 1 * *")).toBe("1st of the month at 09:30");
    expect(humaniseCron("15 8 * * 5")).toBe("15 8 * * 5");
  });
});

describe("the cron of a schedule period (D119)", () => {
  it("runs a period on a day of the month after it ends", () => {
    expect(toPeriodCron("LastMonth", 3, "09:00")).toBe("0 9 3 * *");
    expect(toPeriodCron("LastQuarter", 3, "09:00")).toBe("0 9 3 1,4,7,10 *");
    expect(toPeriodCron("LastHalfYear", 15, "08:30")).toBe("30 8 15 1,7 *");
    expect(toPeriodCron("LastYear", 28, "23:05")).toBe("5 23 28 1 *");
  });

  it("reads the period, the day and the time of the four crons, and nothing else", () => {
    expect(fromPeriodCron("0 9 3 * *")).toEqual({ period: "LastMonth", day: 3, time: "09:00" });
    expect(fromPeriodCron("0 9 3 1,4,7,10 *")).toEqual({ period: "LastQuarter", day: 3, time: "09:00" });
    expect(fromPeriodCron("30 8 15 1,7 *")).toEqual({ period: "LastHalfYear", day: 15, time: "08:30" });
    expect(fromPeriodCron("5 23 28 1 *")).toEqual({ period: "LastYear", day: 28, time: "23:05" });
    expect(fromPeriodCron("0 9 * * *")).toBeNull();
    expect(fromPeriodCron("0 9 * * 1")).toBeNull();
    expect(fromPeriodCron("0 9 3 2 *")).toBeNull();
  });

  it("humanises the four crons by their day, and keeps the texts of today", () => {
    expect(humaniseCron("0 9 3 * *")).toBe("day 3 of each month at 09:00");
    expect(humaniseCron("0 9 3 1,4,7,10 *")).toBe("day 3 of each quarter at 09:00");
    expect(humaniseCron("30 8 15 1,7 *")).toBe("day 15 of each half year at 08:30");
    expect(humaniseCron("5 23 28 1 *")).toBe("day 28 of each year at 23:05");
    expect(humaniseCron("30 9 1 * *")).toBe("1st of the month at 09:30");
    expect(humaniseCron("0 9 * * *")).toBe("every day at 09:00");
  });
});

describe("the yearly frequency of the Due Diligence Register (D132)", () => {
  it("runs on 1 July at the time chosen, and reads back", () => {
    expect(toCron("yearly", "02:00")).toBe("0 2 1 7 *");
    expect(toCron("yearly", "23:45")).toBe("45 23 1 7 *");
    expect(fromCron("0 2 1 7 *")).toEqual({ preset: "yearly", time: "02:00" });
    expect(humaniseCron("0 2 1 7 *")).toBe("1 July at 02:00");
    expect(fromPeriodCron("0 2 1 7 *")).toBeNull();
  });
});

