// performance-report R37 (D116): the period form of the Performance Report. The server knows no named period; the
// form turns a choice into the dates it sends, from the last final day D (today less two days, UTC).

export type PeriodChoice = "last-12-months" | "this-year" | "last-month" | "last-quarter" | "since-first-day" | "choose-dates";

export type PeriodDates = { from?: string; to?: string };

/** The choices of the select "Period", in their order; "Last 12 months" is selected. */
export const periodChoices: { value: PeriodChoice; label: string }[] = [];

/** The dates a choice sends, with `lastFinal` the last final day. "Choose dates" sends the dates chosen. */
export function periodDates(_choice: PeriodChoice, _lastFinal: string): PeriodDates {
  return {};
}

/** The line under the select. */
export function periodLine(_dates: PeriodDates): string {
  return "";
}
