// customer-portal-performance "The period": four periods counted back from the last valued day D. Stub of the red step.

export type PeriodChoice = "90 days" | "This year" | "1 year" | "Since the first day";

export const periodChoices: PeriodChoice[] = [];

/** The `from` a choice sends; none for "Since the first day". */
export function periodFrom(choice: PeriodChoice, valuedThrough: string): string | undefined {
  void choice;
  void valuedThrough;
  return undefined;
}
