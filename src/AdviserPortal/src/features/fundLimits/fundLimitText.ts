// adviser-portal-fund-limits "Dates, amounts and words". Every figure is a field of a read: nothing is added, compared or rounded here.

import type { StatusTone } from "@/components/portal";
import type { LimitBreachSummary, LimitRange } from "@/features/fundLimits/fundLimitsApi";
import { assetCategoryLabel } from "@/features/portfolios/assetCategories";
import { formatAmount } from "@/shared/format/money";

export const noUnit = "No unit";
export const notCheckedYet = "Not checked yet";
export const noTaxSettings = "No tax settings";

// A value with no words here is shown as the server sent it, as everywhere in the pages of a fund.

export const groupWords: Record<string, string> = { InvestmentPolicy: "Investment policy limit", PieRequirement: "PIE requirement" };
export const sourceWords: Record<string, string> = { Measured: "Measured by the platform", Recorded: "Recorded by a person" };
export const breachStatusWords: Record<string, string> = { Open: "Open", Ended: "Ended", Withdrawn: "Withdrawn" };

/** What the firm said of a breach. The words say who said it: it is no finding of the platform (point 9). */
export const outcomeWords: Record<string, string> = {
  Material: "Assessed as material",
  NotMaterial: "Assessed as not material",
  RequirementNotMet: "Assessed: the requirement was not met",
  ExceptionApplies: "Assessed: an exception applies",
};

export const notAssessed = "Not assessed";

/** The words of a limit that the platform measures. */
export function kindWords(kind: string, category: string | null): string {
  switch (kind) {
    case "MixRange":
      return `${assetCategoryLabel(category ?? "")}, share of the assets`;
    case "MinimumInvestors":
      return "Number of investors";
    case "MaximumInvestorInterest":
      return "Largest investor, share of the units";
    default:
      return kind;
  }
}

/** The words of the limit of a breach: of its kind, or the title that a person gave it. */
export const limitWords = ({ kind, category, title }: Pick<LimitBreachSummary, "kind" | "category" | "title">) =>
  kind === null ? (title ?? "") : kindWords(kind, category);

/** A share of the assets has 2 decimals, and a share of the units 4, as the server sends them. */
export const assetShareText = (percent: number) => `${formatAmount(percent, 2)}%`;
export const unitShareText = (percent: number) => `${formatAmount(percent, 4)}%`;

/** A measure as the server sent it, by the kind of its limit. */
export function measureText(kind: string | null, measured: number): string {
  switch (kind) {
    case "MixRange":
      return assetShareText(measured);
    case "MinimumInvestors":
      return formatAmount(measured);
    default:
      return unitShareText(measured);
  }
}

/** The three measures of a measured breach in one line, or null for one that a person recorded. */
export function measuresText({ kind, firstMeasured, peakMeasured, lastMeasured }: LimitBreachSummary): string | null {
  return firstMeasured === null || peakMeasured === null || lastMeasured === null
    ? null
    : `First ${measureText(kind, firstMeasured)}, furthest ${measureText(kind, peakMeasured)}, last ${measureText(kind, lastMeasured)}`;
}

/** The range of a limit, by the ends it has. Point 11: no page says how far a measure is from it. */
export function rangeWords({ min, max }: LimitRange): string {
  if (min !== null && max !== null) {
    return `${min}% to ${max}%`;
  }
  return min !== null ? `At least ${min}` : max !== null ? `At most ${max}%` : "No range";
}

/** "3 breach(es) open, 2 not assessed.", in its two parts: only the second waits for a person. */
export const openBreaches = (count: number) => `${count} breach(es) open,`;
export const toAssess = (count: number) => `${count} not assessed.`;

/** Point 10: no status of these pages has the tone of a good state. */
export const breachStatusTone = (status: string): StatusTone => (status === "Open" ? "attention" : "neutral");

/** What the check of a day read for a limit. "Inside" is a measure, and no good state of the fund. */
export const lineStatusWords: Record<string, string> = { Inside: "Inside", Outside: "Outside", NotChecked: "Not checked" };
export const lineStatusTone = (status: string): StatusTone => (status === "Outside" ? "attention" : "neutral");

/** Why a line is not checked. */
export const lineReasonWords: Record<string, string> = {
  ValuationIncomplete: "The fund valuation of this day leaves something out, so a share would be of the wrong whole.",
  NoAssets: "The assets of the fund came to 0 or less on this day.",
  NoUnits: "No unit was on issue at the end of this day.",
};

/** Whether a breach still waits for a person to assess it. A withdrawn one counts nowhere. */
export const waitsForAssessment = ({ status, assessed }: Pick<LimitBreachSummary, "status" | "assessed">) => status !== "Withdrawn" && !assessed;

const failedOnThisQuarterEnd = "Failed on this quarter end.";

/** The state of a quarter end of a PIE, or of a requirement on it. */
export const requirementStateWords: Record<string, string> = {
  Met: "Inside",
  NotChecked: "Not checked",
  Excepted: "Failed; assessed: an exception applies",
  Disregarded: "Failed, in a disregarded quarter",
  FirstQuarter: failedOnThisQuarterEnd,
  NotRemedied: "Failed on this quarter end and on the one before",
};

/** Whether a state is a failure that counts. */
export const isFailureThatCounts = (state: string) => state === "FirstQuarter" || state === "NotRemedied";

/** Why a breach ended. A limit goes away with its range, or for the two limits of the investors with the last PIE day. */
export function endReasonWords({ endReason, kind }: Pick<LimitBreachSummary, "endReason" | "kind">): string | null {
  switch (endReason) {
    case "BackInside":
      return "A check read the limit inside its range again.";
    case "LimitRemoved":
      return kind === "MixRange"
        ? "The target investment mix has no range for this category any more."
        : "The fund is not checked against this requirement any more: its last PIE day has passed.";
    case "ByPerson":
      return "Ended by a person.";
    default:
      return endReason;
  }
}

export const daysText = (days: number) => `${days} day(s)`;
export const notStated = "Not stated";
export const notEnded = "Not ended";
export const notAvailable = "Not available";
