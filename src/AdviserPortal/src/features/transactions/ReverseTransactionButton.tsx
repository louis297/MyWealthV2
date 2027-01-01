import { useState } from "react";
import { Link } from "react-router";
import { Messages, recordLinkClass } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { kindLabel, ratioText } from "@/features/corporateActions/corporateActionText";
import { isBookedInClosedPeriod } from "@/features/periodClose/closedPeriod";
import { useClosedThrough } from "@/features/periodClose/useClosedThrough";
import { typeWords } from "@/features/transactions/transactionTypes";
import { useReverseTransactionMutation } from "@/features/transactions/transactionsApi";

/**
 * D27: Reverse is offered on a posted item that is not a Reversal, is not reversed, and has a hand-reversible
 * source (`Manual`; rebalances R28 took `Rebalance` out). The portal does not read the custody mode for it
 * (transaction-source §9).
 * adjustment-review D106: Reverse is never offered on an `Adjustment`, also one with source `Manual`.
 */
export function canReverse(
  item: {
    type: string;
    reversedByTransactionId?: string | null;
    source?: { kind: string } | null;
  },
) {
  const handReversible = item.source?.kind === "Manual";
  return handReversible && item.type !== "Reversal" && item.type !== "Adjustment" && !item.reversedByTransactionId;
}

/** Adjustments §9: the label of an adjustment reason. */
export function adjustmentReasonLabel(reason: string) {
  switch (reason) {
    case "EntryError":
      return "Entry error";
    case "CorporateAction":
      return "Corporate action";
    case "ReconciliationBreak":
      return "Reconciliation";
    case "Other":
      return "Other";
    default:
      return reason;
  }
}

/** adviser-portal-fund-tax FT35: the two Transactions of the tax of a fund, by what they are for. */
const fundTaxTypeWords: Record<string, string> = {
  UnitCancellation: "Units cancelled for tax",
  UnitIssue: "Units issued for a tax credit",
};

/** D57: the type of a transaction; the remainder write-off of an account closure reads as rounding. D68: an
 * entitlement posting reads as its corporate action, for example "Share split 2 for 1". */
export function transactionTypeLabel(item: {
  type: string;
  source?: { kind: string } | null;
  corporateAction?: { kind: string; ratioNew: number; ratioHeld: number } | null;
  dividend?: { instrument: { symbol: string } } | null;
  advisoryFee?: { chargeId: string } | null;
  fundTax?: { outcome: string } | null;
}) {
  // adviser-portal-advisory-fees FA26: an advisory fee collection; another standalone fee keeps its type.
  if (item.advisoryFee) {
    return "Advisory fee";
  }
  if (item.fundTax && fundTaxTypeWords[item.type]) {
    return fundTaxTypeWords[item.type];
  }
  // dividends D100: "Dividend <symbol>".
  if (item.dividend) {
    return `Dividend ${item.dividend.instrument.symbol}`;
  }
  if (item.corporateAction) {
    return `${kindLabel(item.corporateAction.kind)} ${ratioText(item.corporateAction)}`;
  }
  return item.type === "CloseOut" && item.source?.kind === "AccountClosure" ? "Close out (rounding)" : typeWords(item.type);
}

/** D26: the "Source" line on `/transactions/:id`. The source id is not shown. */
export function sourceLabel(kind: string | undefined) {
  switch (kind) {
    case "Manual":
      return "Entered by hand";
    case "Rebalance":
      return "Rebalance";
    case "Seed":
      return "Test seed";
    case "BankFeed":
      return "Bank feed";
    case "Payment":
      return "Withdrawal";
    case "AccountClosure":
      return "Account closure";
    case "InterestRun":
      return "Interest run";
    case "CorporateAction":
      return "Corporate action";
    case "InKindTransfer":
      return "In-kind transfer";
    case "OrderFill":
      return "Order";
    case "Migration":
      return "Migration batch";
    case "AdjustmentRequest":
      return "Adjustment request";
    case "AdvisoryFeeRun":
      return "Advisory fee run";
    // adviser-portal-fund-dealing UD25.
    case "DealingInstruction":
      return "Application or redemption";
    case "DealingSettlement":
      return "Dealing settlement";
    case "FundChargePayment":
      return "Fund charge payment";
    // adviser-portal-fund-pricing-errors PE32.
    case "PricingErrorCompensation":
      return "Pricing error compensation";
    case "PricingErrorPayment":
      return "Firm's payment for a pricing error";
    // adviser-portal-fund-tax FT35.
    case "FundTax":
      return "Tax of a managed fund";
    case "FundTaxPayment":
      return "Tax payment of a managed fund";
    default:
      return kind;
  }
}

function problemMessages(error: unknown): string[] {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return [];
  }
  const data = (error as { data?: { errors?: Record<string, string[]>; detail?: string } }).data;
  if (data?.errors) {
    return Object.values(data.errors).flat();
  }
  if (data?.detail) {
    return [data.detail];
  }
  return [];
}

/**
 * adviser-portal-period-close CL12, CL13: on `/transactions` and the account activity, where D27 offers Reverse, a
 * Transaction booked in the closed period shows "Closed period" in place of the button. The lists use the copy of the
 * Tenant item the shell holds; a click on a stale button gets the 400 of period-close R20.
 */
export function ListReverseAction({ item }: { item: { id: string; bookedAt: string } }) {
  const { closedThrough } = useClosedThrough(false);
  return isBookedInClosedPeriod(item.bookedAt, closedThrough)
    ? <span className="text-muted-foreground text-sm">Closed period</span>
    : <ReverseTransactionButton id={item.id} />;
}

export function ReverseTransactionButton({ id }: { id: string }) {
  const [idempotencyKey] = useState(() => crypto.randomUUID());
  const [reversedId, setReversedId] = useState<string | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const [reverseTransaction] = useReverseTransactionMutation();

  async function onReverse() {
    try {
      const created = await reverseTransaction({ id, idempotencyKey }).unwrap();
      setMessages([]);
      setReversedId(created.id);
    } catch (error: unknown) {
      setMessages(problemMessages(error));
    }
  }

  // names-not-ids Decision 6: the Reversal is linked by what it is, not by its id.
  if (reversedId) {
    return (
      <span className="inline-flex flex-wrap items-center gap-2">
        <span>Reversed.</span>
        <Link to={`/transactions/${reversedId}`} className={recordLinkClass}>
          View the reversal
        </Link>
      </span>
    );
  }

  return (
    <span className="inline-flex flex-wrap items-center gap-2">
      <Button type="button" variant="outline" size="sm" onClick={() => void onReverse()}>
        Reverse
      </Button>
      <Messages messages={messages} />
    </span>
  );
}
