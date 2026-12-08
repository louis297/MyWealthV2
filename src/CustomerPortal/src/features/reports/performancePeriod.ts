// performance-report R38 (C88), as R37 (D116) of the Adviser Portal: the period form of the Performance Report. The
// server knows no named period; the form turns a choice into the dates it sends, from the last final day D (today
// less two days, UTC).
import { addDays, addMonths, lastOfMonth } from "@/shared/time/days";

export type PeriodChoice = "last-12-months" | "this-year" | "last-month" | "last-quarter" | "since-first-day" | "choose-dates";

export type PeriodDates = { from?: string; to?: string };

/** The choices of the select "Period", in their order; "Last 12 months" is selected. */
export const periodChoices: { value: PeriodChoice; label: string }[] = [
  { value: "last-12-months", label: "Last 12 months" },
  { value: "this-year", label: "This year so far" },
  { value: "last-month", label: "Last month" },
  { value: "last-quarter", label: "Last quarter" },
  { value: "since-first-day", label: "Since the first day" },
  { value: "choose-dates", label: "Choose dates" },
];

/** The latest span of `months` calendar months, starting in a month that is a multiple of `months`, whose last day is on or before `lastFinal`. */
export function latestWhole(lastFinal: string, months: number): PeriodDates {
  const month = Number(lastFinal.slice(5, 7));
  const startMonth = Math.floor((month - 1) / months) * months + 1;
  const start = `${lastFinal.slice(0, 4)}-${String(startMonth).padStart(2, "0")}-01`;
  const end = lastOfMonth(addMonths(start, months - 1));
  return end <= lastFinal ? { from: start, to: end } : { from: addMonths(start, -months), to: addDays(start, -1) };
}

/** The dates a choice sends, with `lastFinal` the last final day. "Choose dates" sends the dates chosen. */
export function periodDates(choice: PeriodChoice, lastFinal: string): PeriodDates {
  switch (choice) {
    case "last-12-months":
      return { from: addDays(addMonths(lastFinal, -12), 1) };
    case "this-year":
      return { from: `${lastFinal.slice(0, 4)}-01-01` };
    case "last-month":
      return latestWhole(lastFinal, 1);
    case "last-quarter":
      return latestWhole(lastFinal, 3);
    default:
      return {};
  }
}

/** The line under the select. */
export function periodLine(dates: PeriodDates): string {
  if (dates.from && dates.to) {
    return `${dates.from} to ${dates.to}`;
  }
  return dates.from ? `${dates.from} to the last valued day` : "The first valued day to the last valued day";
}
