import type { StatusTone } from "@/components/portal";
/** D34, D50: the status labels of the Bank receipts pages. */
export function statusLabel(status: string) {
  switch (status) {
    case "ReturnRequested":
      return "To be returned";
    case "ReturnSent":
      return "Return sent";
    default:
      return status;
  }
}

/** adviser-portal-page-pass "Tones", a bank receipt. A receipt that was returned ended as a TenantAdmin decided. */
export function statementLineStatusTone(status: string): StatusTone {
  switch (status) {
    case "Unmatched":
      return "attention";
    case "Matched":
      return "done";
    case "ReturnRequested":
    case "ReturnSent":
      return "progress";
    default:
      return "neutral";
  }
}

/** fund-dealing R28: whether a line names a dealing settlement. The platform's reference of one starts with `DS-`. */
export const namesDealingSettlement = (reference: string | null | undefined) => /^\s*DS-/i.test(reference ?? "");

/** fund-pricing-errors R33: whether a line names a pricing error. The platform's reference of a firm compensation payment starts
 * with `PE-`. */
export const namesPricingError = (reference: string | null | undefined) => /^\s*PE-/i.test(reference ?? "");

/** The words of a `SettlementMismatch`: one code for a trade settlement, a dealing settlement and a pricing error, which the
 * reference of the line tells apart (adviser-portal-fund-dealing UD28; adviser-portal-fund-pricing-errors PE36). */
function mismatchWords(reference: string | null) {
  if (namesPricingError(reference)) {
    return "Names a pricing error and is not its payment";
  }
  return namesDealingSettlement(reference) ? "The amount is not that of the dealing settlement it names" : "Does not match the trade settlement";
}

/** D34: the reason labels of an unmatched receipt. `undefined` is a line with no reference read. */
export function reasonLabel(reason: string | null | undefined, reference?: string | null) {
  switch (reason) {
    case "NoReference":
      return "No valid reference";
    case "UnknownReference":
      return "Reference not found";
    case "SeveralReferences":
      return "More than one reference";
    case "CurrencyMismatch":
      return "Account in another currency";
    case "AccountClosed":
      return "Account closed";
    case "CustomerDisabled":
      return "Customer disabled";
    // adviser-portal-due-diligence DD26: due-diligence-decision R33.
    case "CustomerRestricted":
      return "Customer restricted";
    case "AmountPrecision":
      return "Amount has too many decimals";
    case "PaymentMismatch":
      return "Amount differs from the payment";
    case "UnknownPayment":
      return "Payment out not recognised";
    case "UnknownReturn":
      return "Return not recognised";
    case "RecallNotCovered":
      return "Recalled, but the cash is gone";
    case "ReturnRejected":
      return "Bank refused the return";
    case "AccountClosing":
      return "Account being closed";
    case "SettlementMismatch":
      return reference === undefined ? "Does not match the settlement it names" : mismatchWords(reference);
    case "DividendMismatch":
      return "Names a dividend but does not fit it";
    // adviser-portal-managed-funds FU39: managed-funds R22, fund-units R46.
    case "NoFundAccount":
      return "The fund has no account in this currency";
    case "FundHasUnit":
      return "The fund has units: money comes in by an application";
    default:
      return reason ?? "";
  }
}

/** D78: what a TenantAdmin does with a receipt that does not match its trade settlement, its dealing settlement or its pricing
 * error. */
export const settlementMismatchSentence = (reference: string | null) =>
  `Return it to the ${namesDealingSettlement(reference) || namesPricingError(reference) ? "payer" : "broker"}, or ignore it with a note.`;

/** D35: the label of the last action. */
export function actionLabel(action: string) {
  switch (action) {
    case "ReturnRequested":
      return "Marked to be returned";
    case "Unmatched":
      return "Match undone";
    default:
      return action;
  }
}

export function problemStatus(error: unknown): number | undefined {
  return typeof error === "object" && error !== null && "status" in error && typeof error.status === "number"
    ? error.status
    : undefined;
}

/** The field errors and other messages of a 400 (`errors`), or the detail of another problem. */
export function problemMessages(error: unknown): { fields: Record<string, string[]>; messages: string[] } {
  const data = typeof error === "object" && error !== null && "data" in error
    ? (error as { data?: { errors?: Record<string, string[]>; detail?: string; title?: string } }).data
    : undefined;
  const fields: Record<string, string[]> = {};
  const messages: string[] = [];
  for (const [key, values] of Object.entries(data?.errors ?? {})) {
    if (key) {
      fields[key.toLowerCase()] = values;
    } else {
      messages.push(...values);
    }
  }
  if (!data?.errors && data?.detail) {
    messages.push(data.detail);
  }
  return { fields, messages };
}

/** D35, D49, D50: how a matched line was matched. */
export function methodLabel(method: string) {
  switch (method) {
    case "Manual":
      return "Matched by hand";
    case "Payment":
      return "Paid by the platform";
    case "PaymentReturn":
      return "Payment returned";
    case "Recall":
      return "Recalled by the payer's bank";
    case "Settlement":
      return "Trade settlement";
    // adviser-portal-fund-dealing UD28.
    case "DealingSettlement":
      return "Dealing settlement";
    case "Migration":
      return "Migration batch";
    case "Dividend":
      return "Dividend";
    // adviser-portal-managed-funds FU39: managed-funds R23.
    case "Interest":
      return "The bank's interest";
    // adviser-portal-fund-charges FC19.
    case "FundCharge":
      return "Fund charge";
    // adviser-portal-fund-pricing-errors PE36.
    case "PricingErrorPayment":
      return "Firm's payment for a pricing error";
    // adviser-portal-fund-tax FT38.
    case "FundTaxPayment":
      return "Tax payment of a fund";
    default:
      return "Matched by reference";
  }
}
