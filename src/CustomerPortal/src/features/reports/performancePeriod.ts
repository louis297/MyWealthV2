// performance-report R38 (C88): the period form of the Performance Report, as D116 of the Adviser Portal.

export type PeriodChoice = "last-12-months" | "this-year" | "last-month" | "last-quarter" | "since-first-day" | "choose-dates";

export type PeriodDates = { from?: string; to?: string };

export const periodChoices: { value: PeriodChoice; label: string }[] = [];

export function periodDates(_choice: PeriodChoice, _lastFinal: string): PeriodDates {
  return {};
}

export function periodLine(_dates: PeriodDates): string {
  return "";
}
