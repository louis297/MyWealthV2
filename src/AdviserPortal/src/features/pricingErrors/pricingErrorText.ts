import type { StatusTone } from "@/components/portal";
import type { ManagedFundUnit } from "@/features/managedFunds/managedFundsApi";
import type { PricingErrorSummary, UnitPriceCheck } from "@/features/pricingErrors/pricingErrorsApi";
import { formatAmount } from "@/shared/format/money";
import { addDays } from "@/shared/time/days";

// adviser-portal-fund-pricing-errors "Dates, amounts and words". Every figure is a field of a read; nothing is worked out here.

/** The status of a pricing error, but for whether an applied one is settled. */
export const errorStatusWords: Record<string, string> = {
  Draft: "Draft",
  Proposed: "Proposed, waits for a second person",
  Approved: "Approved, waits for the valuation run",
  Applied: "Applied",
  NotMaterial: "Not material",
};

type StatusOfError = Pick<PricingErrorSummary, "status" | "settled">;

export const errorStatus = ({ status, settled }: StatusOfError) =>
  status === "Applied" ? `Applied, ${settled ? "settled" : "not settled"}` : (errorStatusWords[status] ?? status);

/** What a person proposed, or two people decided. */
export const outcomeWords: Record<string, string> = { Material: "Material", NotMaterial: "Not material" };

export const positionWords: Record<string, string> = {
  Disadvantaged: "Got too little",
  Advantaged: "Got too much",
  Unaffected: "No difference",
};

export const remedyWords: Record<string, string> = {
  Units: "Units issued",
  Payment: "Money paid into the account",
  OutsidePlatform: "Paid by the firm, outside the platform",
};

export const expectedRemedyWords: Record<string, string> = {
  Units: "Expected: units",
  Payment: "Expected: money into the account",
  OutsidePlatform: "Expected: the firm pays outside the platform",
};

export const dealKindWords: Record<string, string> = {
  Application: "Application",
  Redemption: "Redemption",
  TaxCancellation: "Units cancelled for tax",
  TaxIssue: "Units issued for a tax credit",
};

/** What waits for a person, and what waits for a run; every other status is plain text. */
export function errorTone({ status, settled }: StatusOfError): StatusTone | null {
  if (status === "Approved") {
    return "progress";
  }
  return status === "Proposed" || (status === "Applied" && !settled) ? "attention" : null;
}

/** "2026-12-21 to 2026-12-22", or the one day. */
export const errorDays = ({ firstDay, lastDay }: Pick<PricingErrorSummary, "firstDay" | "lastDay">) =>
  firstDay === lastDay ? firstDay : `${firstDay} to ${lastDay}`;

/** "+0.49%", "-0.12%": a difference with its sign and the two decimals the server keeps. */
export const differenceText = (percent: number) => `${percent > 0 ? "+" : ""}${formatAmount(percent, 2)}%`;

/** "0.30%": the threshold of the fund on the day. */
export const thresholdText = (percent: number) => `${formatAmount(percent, 2)}%`;

/** Null on a check that leaves something out. */
export const reachesWords = (reaches: boolean | null) =>
  reaches === null ? null : reaches ? "At or above the threshold" : "Below the threshold";

/** fund-pricing-errors R7: a check covers at most 31 days, so its last day is at most 30 days after its first. */
const daysAfterTheFirst = 30;
export const lastDayOfACheck = (from: string) => addDays(from, daysAfterTheFirst);
export const firstDayOfACheck = (to: string) => addDays(to, -daysAfterTheFirst);

type Comparison = Pick<UnitPriceCheck, "publishedPrice" | "checkedPrice">;

/** Point 5: the checked price is not the published price. The percentage can round a small difference to 0.00. */
export const differs = (check: Comparison) => check.checkedPrice !== null && check.checkedPrice !== check.publishedPrice;

/** PE5: a day that a new pricing error could name, but for its dealing. */
export const canBeInAnError = (check: Comparison & Pick<UnitPriceCheck, "complete" | "pricingErrorId">) =>
  differs(check) && check.complete && check.pricingErrorId === null;

export const isDealt = (unit: Pick<ManagedFundUnit, "dealtThrough">, date: string) => unit.dealtThrough !== null && date <= unit.dealtThrough;

export const notDealtSentence = (date: string) => `The dealing of ${date} is not done yet.`;
