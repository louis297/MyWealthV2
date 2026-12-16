export type CronPreset = "daily" | "weekly" | "monthly" | "yearly";

export function toCron(preset: CronPreset, time: string): string {
  const [hourText, minuteText] = time.split(":");
  const minute = Number(minuteText);
  const hour = Number(hourText);
  if (preset === "weekly") {
    return `${minute} ${hour} * * 1`;
  }
  if (preset === "monthly") {
    return `${minute} ${hour} 1 * *`;
  }
  // D132: the Due Diligence Register counts the year that ends on the day before a run.
  if (preset === "yearly") {
    return `${minute} ${hour} 1 7 *`;
  }
  return `${minute} ${hour} * * *`;
}

function clock(minute: string, hour: string): string {
  return `${hour.padStart(2, "0")}:${minute.padStart(2, "0")}`;
}

export function fromCron(cron: string): { preset: CronPreset; time: string } | null {
  const daily = /^(\d+) (\d+) \* \* \*$/.exec(cron);
  if (daily) {
    return { preset: "daily", time: clock(daily[1], daily[2]) };
  }
  const weekly = /^(\d+) (\d+) \* \* 1$/.exec(cron);
  if (weekly) {
    return { preset: "weekly", time: clock(weekly[1], weekly[2]) };
  }
  const monthly = /^(\d+) (\d+) 1 \* \*$/.exec(cron);
  if (monthly) {
    return { preset: "monthly", time: clock(monthly[1], monthly[2]) };
  }
  const yearly = /^(\d+) (\d+) 1 7 \*$/.exec(cron);
  if (yearly) {
    return { preset: "yearly", time: clock(yearly[1], yearly[2]) };
  }
  return null;
}

export function humaniseCron(cron: string): string {
  const daily = /^(\d+) (\d+) \* \* \*$/.exec(cron);
  if (daily) {
    return `every day at ${clock(daily[1], daily[2])}`;
  }
  const weekly = /^(\d+) (\d+) \* \* 1$/.exec(cron);
  if (weekly) {
    return `every Monday at ${clock(weekly[1], weekly[2])}`;
  }
  const monthly = /^(\d+) (\d+) 1 \* \*$/.exec(cron);
  if (monthly) {
    return `1st of the month at ${clock(monthly[1], monthly[2])}`;
  }
  const yearly = /^(\d+) (\d+) 1 7 \*$/.exec(cron);
  if (yearly) {
    return `1 July at ${clock(yearly[1], yearly[2])}`;
  }
  const period = fromPeriodCron(cron);
  if (period) {
    return `day ${period.day} of each ${schedulePeriodUnits[period.period]} at ${period.time}`;
  }
  return cron;
}

/** D119: the four schedule periods, as `parameters.period` names them. */
export type SchedulePeriod = "LastMonth" | "LastQuarter" | "LastHalfYear" | "LastYear";

export const schedulePeriods: SchedulePeriod[] = ["LastMonth", "LastQuarter", "LastHalfYear", "LastYear"];

export function isSchedulePeriod(value: unknown): value is SchedulePeriod {
  return typeof value === "string" && (schedulePeriods as string[]).includes(value);
}

/** D119: the calendar unit of each period, "month", "quarter", "half year" or "year". */
export const schedulePeriodUnits: Record<SchedulePeriod, string> = {
  LastMonth: "month",
  LastQuarter: "quarter",
  LastHalfYear: "half year",
  LastYear: "year",
};

/** D119: the months a period's cron runs in, the first month after each period ends. */
const periodMonths: Record<SchedulePeriod, string> = {
  LastMonth: "*",
  LastQuarter: "1,4,7,10",
  LastHalfYear: "1,7",
  LastYear: "1",
};

/** D119: the cron of a schedule period, run on `day` of the month after the period ends. */
export function toPeriodCron(period: SchedulePeriod, day: number, time: string): string {
  const [hourText, minuteText] = time.split(":");
  return `${Number(minuteText)} ${Number(hourText)} ${day} ${periodMonths[period]} *`;
}

/** D119: the period, the day and the time of one of the four crons of a schedule period, or null. */
export function fromPeriodCron(cron: string): { period: SchedulePeriod; day: number; time: string } | null {
  const match = /^(\d+) (\d+) (\d+) (\S+) \*$/.exec(cron);
  if (!match) {
    return null;
  }
  const period = schedulePeriods.find((item) => periodMonths[item] === match[4]);
  return period ? { period, day: Number(match[3]), time: clock(match[1], match[2]) } : null;
}
