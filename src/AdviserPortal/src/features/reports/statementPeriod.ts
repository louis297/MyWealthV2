// customer-statement R33 (D120): the period form of the Customer Statement. A request always names two days; the form
// turns a choice into them, from the last final day D (today less two days, UTC).
import type { PeriodDates } from "@/features/reports/performancePeriod";

export type StatementChoice = "last-quarter" | "last-half-year" | "last-month" | "last-year" | "choose-dates";

/** The choices of the select "Period", in their order; "Last quarter" is selected. */
export const statementChoices: { value: StatementChoice; label: string }[] = [];

/** The two days a choice sends, with `lastFinal` the last final day. "Choose dates" sends the dates chosen. */
export function statementDates(choice: StatementChoice, lastFinal: string): PeriodDates {
  void choice;
  void lastFinal;
  return {};
}
