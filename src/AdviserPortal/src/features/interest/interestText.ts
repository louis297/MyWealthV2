import type { StatusTone } from "@/components/portal";
import type { RateBand } from "@/features/interest/interestApi";
import { formatAmount } from "@/shared/format/money";

/** D58: the kind label of a withholding tax. */
export function taxKindLabel(kind: string) {
  switch (kind) {
    case "Rwt":
      return "RWT";
    case "Nrwt":
      return "NRWT";
    case "ForeignWithholding":
      return "Foreign tax";
    default:
      return kind;
  }
}

/** D58: why a withholding rate applies, in words. */
export function basisWords(basis: string) {
  switch (basis) {
    case "Elected":
      return "chosen rate";
    case "Default":
      return "no rate chosen";
    case "NonDeclaration":
      return "no IRD number held";
    case "NonResident":
      return "overseas resident";
    default:
      return basis;
  }
}

export function residencyLabel(residency: string) {
  return residency === "Overseas" ? "Overseas" : "New Zealand";
}

/** D59: "3 % up to 100,000.00, then 2 %". */
export function rateBandsText(bands: RateBand[], decimalPlaces?: number) {
  return bands
    .map((band, index) => {
      const next = bands[index + 1];
      const rate = `${band.ratePercent} %`;
      if (index === 0) {
        return next ? `${rate} up to ${formatAmount(next.from, decimalPlaces)}` : rate;
      }
      return next ? `then ${rate} up to ${formatAmount(next.from, decimalPlaces)}` : `then ${rate}`;
    })
    .join(", ");
}

/** D60: the label of a run's trigger. */
export function triggerLabel(trigger: string) {
  switch (trigger) {
    case "Scheduled":
      return "Daily run";
    case "Manual":
      return "Run by the platform team";
    case "AccountClosure":
      return "Account closure";
    default:
      return trigger;
  }
}

export const inEffectRateMessage =
  "This rate has already been used and cannot be changed. Add a new one from a later date.";

/** D59, adviser-portal-outside-date OD9: when interest is worked out and paid. */
export const ratesHelp =
  "Rates are per year. Interest is worked out on each day's closing balance, two days later, when the day is final. A month is paid by the daily run of the 2nd of the next month (UTC).";

/** D60, adviser-portal-outside-date OD10: why the newest run is as of two days ago. */
export const runsNote =
  "The daily run works out interest up to the last final day, two days before the day it runs. The run of the 2nd pays the month before.";

/** D62, adviser-portal-outside-date OD8: the accrued interest of an account is two days behind. */
export const accruedInterestNote = "The daily run adds each day two days later, when the day is final. Days are UTC days.";

export const runsForbiddenSentence = "Only a firm administrator can see interest runs.";

export const taxProfileConflictSentence = "Someone else changed these details.";

/** adviser-portal-fund-tax-statements TS29: where the number is stored, said in the form that does not store it. */
export const irdStoredBesideSentence = "The IRD number itself is stored and removed with the actions beside it, not with this form.";
export const irdRemoveFirstSentence = "A number is stored. Remove it before you record that the firm does not hold it.";

/** adviser-portal-page-pass "Tones": an interest rate in effect is done; one that starts on a later date is progress. */
export function interestRateStateTone(inEffect: boolean): StatusTone {
  return inEffect ? "done" : "progress";
}
