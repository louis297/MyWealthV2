import { addDays, addMonths } from "@/shared/time/days";

// customer-portal-performance "The period": four periods counted back from the last valued day D of the subject. No
// period sends a `to`: each ends on the last day the subject is valued for.

export type PeriodChoice = "90 days" | "This year" | "1 year" | "Since the first day";

export const periodChoices: PeriodChoice[] = ["90 days", "This year", "1 year", "Since the first day"];

/** The `from` a choice sends with D the last valued day; none for "Since the first day". */
export function periodFrom(choice: PeriodChoice, valuedThrough: string): string | undefined {
  switch (choice) {
    case "90 days":
      return addDays(valuedThrough, -89);
    case "This year":
      return `${valuedThrough.slice(0, 4)}-01-01`;
    case "1 year":
      // As "Last 12 months" of the Performance Report form (C88): the day after D less 12 months.
      return addDays(addMonths(valuedThrough, -12), 1);
    default:
      return undefined;
  }
}
