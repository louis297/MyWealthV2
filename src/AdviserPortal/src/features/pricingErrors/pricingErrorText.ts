import type { ManagedFundUnit } from "@/features/managedFunds/managedFundsApi";
import type { UnitPriceCheck } from "@/features/pricingErrors/pricingErrorsApi";
import { formatAmount } from "@/shared/format/money";

// adviser-portal-fund-pricing-errors "Dates, amounts and words". Every figure is a field of a read; nothing is worked out here.

/** "+0.49%", "-0.12%": a difference with its sign and the two decimals the server keeps. */
export const differenceText = (percent: number) => `${percent > 0 ? "+" : ""}${formatAmount(percent, 2)}%`;

/** "0.30%": the threshold of the fund on the day. */
export const thresholdText = (percent: number) => `${formatAmount(percent, 2)}%`;

/** Null on a check that leaves something out. */
export const reachesWords = (reaches: boolean | null) =>
  reaches === null ? null : reaches ? "At or above the threshold" : "Below the threshold";

type Comparison = Pick<UnitPriceCheck, "publishedPrice" | "checkedPrice">;

/** Point 5: the checked price is not the published price. The percentage can round a small difference to 0.00. */
export const differs = (check: Comparison) => check.checkedPrice !== null && check.checkedPrice !== check.publishedPrice;

/** PE5: a day that a new pricing error could name, but for its dealing. */
export const canBeInAnError = (check: Comparison & Pick<UnitPriceCheck, "complete" | "pricingErrorId">) =>
  differs(check) && check.complete && check.pricingErrorId === null;

export const isDealt = (unit: Pick<ManagedFundUnit, "dealtThrough">, date: string) => unit.dealtThrough !== null && date <= unit.dealtThrough;

export const notDealtSentence = (date: string) => `The dealing of ${date} is not done yet.`;
