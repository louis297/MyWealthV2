import type { FundTaxLine, FundTaxSummary } from "@/features/accounts/accountsApi";
import { formatRoundedMinor } from "@/features/accounts/feeFormat";
import { formatUnits } from "@/features/accounts/unitFormat";
import { formatMoney } from "@/shared/format/money";

// customer-portal-fund-tax "Dates, amounts and words": the words of the Fund Tax Statement, so that a page and a PDF name a thing
// alike.

/** A figure of the tax of a fund. The reads name no currency: each is in NZD (fund-tax-statements R10). */
export const inNzd = (amount: number) => formatMoney(amount, "NZD");

/** A figure whose label names its sign: a loss, or a tax that was credited. */
export const unsigned = (amount: number) => inNzd(Math.abs(amount));

/** The amount attributed of a quarter, which has 8 decimals, to the cent as the Fund Tax Statement prints it (fund-tax-statements R20),
 * and whether what is shown is a loss. */
export function attributed(amount: number) {
  const text = formatRoundedMinor(amount, "NZD");
  return { text, loss: text.startsWith("-") };
}

/** Where a rate comes from (fund-tax R6). */
export const basisWords: Record<string, string> = {
  Notified: "you told us",
  NotNotified: "no rate on file",
  NoIrdNumber: "no IRD number held",
  NonResident: "overseas",
};

/** What was done for a quarter (fund-tax R20). */
export const outcomeWords: Record<string, string> = {
  UnitsCancelled: "Units cancelled",
  UnitsIssued: "Units issued",
  NothingToAdjust: "Nothing to adjust",
  ZeroRated: "Not taxed: your rate is 0%",
  Exited: "Not taxed: you had left the fund",
};

/** Whether a fund taxed the income of a line. One that is not taxed reads as a tax of 0 and no credit used, whatever it stores
 * (fund-tax-statements R3). */
export const isTaxed = ({ outcome }: Pick<FundTaxLine, "outcome">) => outcome !== "ZeroRated" && outcome !== "Exited";

export const incomeLabel = (income: number) => (income < 0 ? "Tax loss" : "Taxable income");

/** How the tax of a year was taken, by the units that it moved. */
export function takenByUnits({ unitsCancelled, unitsIssued }: Pick<FundTaxSummary, "unitsCancelled" | "unitsIssued">) {
  const cancelled = `cancelling ${formatUnits(unitsCancelled)} units`;
  const issued = `issuing ${formatUnits(unitsIssued)} units`;
  if (unitsCancelled > 0) {
    return unitsIssued > 0 ? `By ${cancelled} and ${issued}.` : `By ${cancelled}.`;
  }
  return unitsIssued > 0 ? `By ${issued}.` : "No unit was cancelled or issued.";
}
