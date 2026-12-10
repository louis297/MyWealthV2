// customer-statement R33 (D120): the period form of the Customer Statement. A request always names two days; the form
// turns a choice into them, from the last final day D (today less two days, UTC).
import { latestWhole, type PeriodDates } from "@/features/reports/performancePeriod";

export type StatementChoice = "last-quarter" | "last-half-year" | "last-month" | "last-year" | "choose-dates";

/** The choices of the select "Period", in their order; "Last quarter" is selected. */
export const statementChoices: { value: StatementChoice; label: string }[] = [
  { value: "last-quarter", label: "Last quarter" },
  { value: "last-half-year", label: "Last half year" },
  { value: "last-month", label: "Last month" },
  { value: "last-year", label: "Last year" },
  { value: "choose-dates", label: "Choose dates" },
];

/** D129 (funds-under-management-report R42): the choices of the firm's report, "Last month" first and selected. */
export const firmChoices: { value: StatementChoice; label: string }[] = [
  { value: "last-month", label: "Last month" },
  { value: "last-quarter", label: "Last quarter" },
  { value: "last-half-year", label: "Last half year" },
  { value: "last-year", label: "Last year" },
  { value: "choose-dates", label: "Choose dates" },
];

/** The two days a choice sends: the latest whole calendar period whose last day is on or before `lastFinal`. "Choose
 * dates" sends the dates chosen. */
export function statementDates(choice: StatementChoice, lastFinal: string): PeriodDates {
  switch (choice) {
    case "last-quarter":
      return latestWhole(lastFinal, 3);
    case "last-half-year":
      return latestWhole(lastFinal, 6);
    case "last-month":
      return latestWhole(lastFinal, 1);
    case "last-year":
      return latestWhole(lastFinal, 12);
    default:
      return {};
  }
}
