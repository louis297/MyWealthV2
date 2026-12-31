import type { ManagedFund } from "@/features/managedFunds/managedFundsApi";
import { formatAmount } from "@/shared/format/money";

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

/** A total of a day, or the amount of a line, with the 8 decimals the server keeps. */
export const incomeText = (amount: number) => formatAmount(amount, 8);

/** A credit, or a value in NZD that the server keeps to the cent. */
export const centsText = (amount: number) => formatAmount(amount, 2);

export const taxLossOfTheDay = "Tax loss of the day";

// The words of the tax settings. A value with no words here is shown as the server sent it, as everywhere in this feature (FI29).

export const settingsStateWords: Record<string, string> = { InEffect: "In effect", Pending: "Not yet in effect" };
export const attributionPeriodWords: Record<string, string> = { Day: "A day" };
export const calculationOptionWords: Record<string, string> = { Quarterly: "Each quarter" };
