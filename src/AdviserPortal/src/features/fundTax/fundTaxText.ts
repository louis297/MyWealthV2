import type { ManagedFund } from "@/features/managedFunds/managedFundsApi";

// adviser-portal-fund-income "Dates, amounts and words". Every figure is a field of a read: nothing is added or rounded here.

type DaysOfTax = Pick<ManagedFund, "multiRatePieFrom" | "incomeThrough" | "valuedThrough">;

/**
 * Whether the income of a fund is behind: its tax settings have begun by the day it is valued through, and its income is not worked
 * out through that day. A fund that is not valued yet is not behind. The dates are ISO days, which compare as text.
 */
export const isIncomeBehind = ({ multiRatePieFrom, incomeThrough, valuedThrough }: DaysOfTax) =>
  multiRatePieFrom !== null
  && valuedThrough !== null
  && multiRatePieFrom <= valuedThrough
  && (incomeThrough === null || incomeThrough < valuedThrough);

export const noTaxSettings = "No tax settings";
export const notWorkedOutYet = "Not worked out yet";
export const notValuedYet = "Not valued yet";

// The words of the tax settings. A value with no words here is shown as the server sent it, as everywhere in this feature (FI29).

export const settingsStateWords: Record<string, string> = { InEffect: "In effect", Pending: "Not yet in effect" };
export const attributionPeriodWords: Record<string, string> = { Day: "A day" };
export const calculationOptionWords: Record<string, string> = { Quarterly: "Each quarter" };
