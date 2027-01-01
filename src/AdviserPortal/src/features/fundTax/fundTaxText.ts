import type { ManagedFund } from "@/features/managedFunds/managedFundsApi";
import { formatUnits } from "@/features/managedFunds/units";
import { formatAmount } from "@/shared/format/money";

// adviser-portal-fund-income "Dates, amounts and words". Every figure is a field of a read: nothing is added or rounded here.

type DaysOfTax = Pick<ManagedFund, "multiRatePieFrom" | "multiRatePieTo" | "incomeThrough" | "valuedThrough">;

/**
 * Whether the income of a fund is behind: its tax settings have begun by the day it is valued through, and its income is not worked
 * out through that day. No income is worked out after a last PIE day, so that day is the bound when it is the earlier one
 * (adviser-portal-fund-limits FL31). A fund that is not valued yet is not behind. The dates are ISO days, which compare as text.
 */
export function isIncomeBehind({ multiRatePieFrom, multiRatePieTo, incomeThrough, valuedThrough }: DaysOfTax): boolean {
  if (multiRatePieFrom === null || valuedThrough === null) {
    return false;
  }
  const bound = multiRatePieTo !== null && multiRatePieTo < valuedThrough ? multiRatePieTo : valuedThrough;
  return multiRatePieFrom <= bound && (incomeThrough === null || incomeThrough < bound);
}

export const noTaxSettings = "No tax settings";
export const notWorkedOutYet = "Not worked out yet";
export const notValuedYet = "Not valued yet";
export const notAttributedYet = "Not yet";

/** A total of a day, or the amount of a line, with the 8 decimals the server keeps. */
export const incomeText = (amount: number) => formatAmount(amount, 8);

/** A credit, or a value in NZD that the server keeps to the cent. */
export const centsText = (amount: number) => formatAmount(amount, 2);

export const taxLossOfTheDay = "Tax loss of the day";

// The words of the tax settings. A value with no words here is shown as the server sent it, as everywhere in this feature (FI29).

export const settingsStateWords: Record<string, string> = { InEffect: "In effect", Pending: "Not yet in effect" };
export const attributionPeriodWords: Record<string, string> = { Day: "A day" };
export const calculationOptionWords: Record<string, string> = { Quarterly: "Each quarter" };

/** The tables of the lines of a day, by the status of a line, in their order. */
export const lineTables: Record<string, string> = {
  Income: "Income",
  Deduction: "Deductions",
  NotIncome: "Not income",
  NotWorkedOut: "Not worked out",
};

/** Why a line is not income, or is not worked out. */
export const lineReasonWords: Record<string, string> = {
  FairDividendRateMethod: "Not counted as income: the holding is under the fair dividend rate periodic method.",
  ExcludedShareProceeds: "Not counted as income: the proceeds of a sale of a share classified as not foreign or as an exempt ASX-listed share.",
  Treatment: "The platform has no rule for a holding with this FIF treatment.",
  NotValued: "The stored valuation of the account has no value for this holding.",
  NoRate: "No exchange rate.",
};

/** The FIF treatments, in the words of the Back Office (back-office-instruments BO-I10). */
export const treatmentWords: Record<string, string> = {
  NotForeign: "Not foreign (New Zealand issuer)",
  ExemptAsxListed: "Exempt: ASX-listed Australian share",
  ExemptOther: "Exempt: other",
  Attributing: "Attributing interest",
  AttributingNoFdr: "Attributing interest, FDR not allowed",
};

// adviser-portal-fund-tax "Dates, amounts and words".

/** Said once on a page whose cells name no currency. */
export const amountsIn = (currency: string) => `Every amount is in ${currency}.`;

/** The name of a quarter, and its days. */
export const quarterName = ({ quarter, taxYear }: { quarter: number; taxYear: number }) => `Quarter ${quarter} of tax year ${taxYear}`;
export const daysOf = ({ from, to }: { from: string; to: string }) => `${from} to ${to}`;

export const quarterStatusWords: Record<string, string> = { Held: "Held", Ready: "Ready to apply", Applied: "Applied" };
export const dayNotComplete = "A day is not complete";

/** Where the payment of a quarter stands, and whether it waits for a person. Nothing is said before the quarter is applied. */
export function paymentOf(quarter: { status: string; paymentStatus: string; taxPayable: number | null }): { words: string; waits: boolean } {
  switch (quarter.paymentStatus) {
    case "None":
      return { words: quarter.status === "Applied" ? "Nothing to pay" : "", waits: false };
    case "Due":
      return { words: (quarter.taxPayable ?? 0) < 0 ? "A refund, not recorded" : "To pay, not recorded", waits: true };
    default:
      return { words: quarter.paymentStatus, waits: false };
  }
}

/** Point 5: what the two days of a quarter are. The platform claims nothing about them. */
export const twoDaysSentence =
  "The platform works out the two days from the last day of the quarter: the last day of the month after it, and of the second month after it. It sends no reminder and stops nothing on either day.";

/** What was done with a line when its quarter was applied. */
export const outcomeWords: Record<string, string> = {
  UnitsCancelled: "Units cancelled for the tax",
  UnitsIssued: "Units issued for a tax credit",
  NothingToAdjust: "Nothing to cancel or to issue",
  ZeroRated: "Rate of 0 %: no tax worked out",
  Exited: "Left the fund: no tax for the quarter",
};

/** Which way the payment of a quarter goes, in a sentence. */
export const directionWords: Record<string, string> = {
  ToInlandRevenue: "from the fund to Inland Revenue",
  FromInlandRevenue: "from Inland Revenue to the fund",
};

/** Why a quarter uses the rate it uses, in the middle of a sentence. */
export const basisWords: Record<string, string> = {
  Notified: "the rate the customer notified",
  NotNotified: "no rate notified",
  NoIrdNumber: "no IRD number held",
  NonResident: "overseas resident",
};

/** The same words at the start of an option of a filter. */
export const basisOptions = Object.entries(basisWords).map(([name, words]) => ({ name, words: words.charAt(0).toUpperCase() + words.slice(1) }));

export const notAppliedYet = "Not applied yet";

/** How many units were cancelled or issued for a line, or null when none were. */
export const unitsDone = ({ outcome, units }: { outcome: string | null; units: number | null }) =>
  units !== null && units > 0 ? `${formatUnits(units)} ${outcome === "UnitsIssued" ? "issued" : "cancelled"}` : null;

// adviser-portal-fund-tax-statements "Dates, amounts and words".

/** How far a tax year, or the tax of an account in it, has come, and whether it waits for a person. */
export function yearStateOf({ final, through }: { final: boolean; through: string | null }): { words: string; waits: boolean } {
  if (final) {
    return { words: "Final", waits: false };
  }
  return { words: through === null ? "No quarter applied yet" : `Not final: applied through ${through}`, waits: true };
}

export const yearNotComplete = "A day of income was not complete";

/** The kinds of an Inland Revenue file, in the order of its layouts. */
export const fileKindWords: Record<string, string> = {
  PeriodicReturn: "Periodic return file (layout IR852)",
  AnnualReconciliation: "Annual reconciliation file (layout IR853)",
  InvestorCertificates: "Certificates file (layout IR854)",
};

/** What a certificate of a unit holder would lack, in the order of the server. */
export const missingWords: Record<string, string> = { IrdNumber: "IRD number", Address: "Address", DateOfBirth: "Date of birth" };

export const notSet = "Not set";
export const rateChangedSentence = "The rate changed in the year.";

/** What a net tax is for the unit holder, under its figure. Nothing for 0. */
export function netTaxWords(netTax: number): string | null {
  if (netTax === 0) {
    return null;
  }
  return netTax > 0 ? "paid for the unit holder" : "credited to the unit holder";
}
