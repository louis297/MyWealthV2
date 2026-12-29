import type { StatusTone } from "@/components/portal";
import type { BankReconciliationListItem } from "@/features/bankReconciliations/bankReconciliationsApi";

/** D51: the label of a run's status, or of an account without a run. */
export function runStatusLabel(run: Pick<BankReconciliationListItem, "status" | "totals"> | null) {
  if (!run) {
    return "Not run yet";
  }
  switch (run.status) {
    case "Breaks":
      return `${run.totals.breaks.count} breaks`;
    case "NoBankBalance":
      return "No bank balance yet";
    default:
      return run.status;
  }
}

/** adviser-portal-page-pass "Tones", a bank reconciliation run, or an account without one. */
export function runStatusTone(run: Pick<BankReconciliationListItem, "status"> | null): StatusTone {
  switch (run?.status) {
    case "Agreed":
      return "done";
    case "Breaks":
      return "attention";
    case "NoBankBalance":
      return "progress";
    default:
      return "neutral";
  }
}

/** D51: the label of each item kind. */
export function kindLabel(kind: string) {
  switch (kind) {
    case "Unexplained":
      return "Not explained";
    case "MigrationNotPosted":
      return "Received for a migration batch not posted yet";
    case "BankInterest":
      return "Interest paid by the bank";
    case "InterestCredited":
      return "Interest credited to customers";
    case "TaxWithheld":
      return "Tax withheld from customers' interest and dividends";
    case "StatementDifference":
      return "Bank balance differs from the statement lines";
    case "Suspense":
      return "In suspense";
    case "NotProcessed":
      return "Not processed yet";
    case "ReturnInProgress":
      return "Being returned to the payer";
    case "OpeningBalance":
      return "Balance before the first statement line";
    case "Trades":
      return "Trades not settled through the trust account";
    case "FxConversions":
      return "FX conversions not settled through the trust account";
    case "OtherLedgerCash":
      return "Other cash entered on the platform";
    case "OtherClientMoneyAccount":
      return "Cash from another client money account";
    case "UnsettledTrades":
      return "Trades waiting for settlement";
    case "TradesNeedingAction":
      return "Trades that need action";
    case "UnbookedFills":
      return "Settled trades not booked yet";
    case "TradeFees":
      return "Trade fees held in the trust account";
    // adviser-portal-fund-dealing UD28; adviser-portal-fund-pricing-errors PE36: also the cash of a compensation.
    case "UnitDealingUnsettled":
      return "Units dealt or compensation credited, money not yet moved";
    // adviser-portal-advisory-fees FA34.
    case "AdvisoryFees":
      return "Advisory fees held in the trust account";
    case "DividendsNotPosted":
      return "Dividends received, not paid to customers yet";
    case "DividendDifference":
      return "Dividends: difference between the custodian's payment and the customers' credits";
    default:
      return kind;
  }
}

/** D51: the item groups, in the order of R13. */
export const itemClasses = [
  { value: "Break", heading: "Breaks", total: "breaks" },
  { value: "Timing", heading: "Timing", total: "timing" },
  { value: "Known", heading: "Known differences", total: "known" },
] as const;

export const unexplainedSentence = "This should not happen. Report it to the platform team.";

export const inFlightSentence = "Payments sent to the bank appear on both sides when the statement shows them.";
