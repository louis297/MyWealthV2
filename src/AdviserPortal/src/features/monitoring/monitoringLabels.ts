import type { StatusTone } from "@/components/portal";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import type { MonitoringAlert } from "@/features/monitoring/monitoringApi";
import { formatMoney } from "@/shared/format/money";

/** adviser-portal-account-monitoring "Words and tones": the name of each rule, in the order of the filter. */
export const monitoringRules: { value: string; label: string }[] = [
  { value: "PayerName", label: "Payer name" },
  { value: "ExpectedDeposits", label: "Expected deposits" },
  { value: "InAndOut", label: "In and out" },
  { value: "NewPayee", label: "New payee" },
  { value: "OwnerChange", label: "Owner change" },
  { value: "RaisedByPerson", label: "Raised by a person" },
];

/** A rule the page does not know is printed by its name. */
export function ruleLabel(rule: string): string {
  return monitoringRules.find((item) => item.value === rule)?.label ?? rule;
}

/** The rules whose alert keeps a number of the firm's settings (R8). */
const rulesWithNumbers = ["ExpectedDeposits", "InAndOut", "NewPayee"];

export function hasSettingsNumbers(rule: string) {
  return rulesWithNumbers.includes(rule);
}

/** The status of an alert, with the outcome of its closing. A closed alert is neutral whatever its outcome (point 5). */
export function alertStatus(alert: Pick<MonitoringAlert, "status" | "closed">): { word: string; tone: StatusTone } {
  if (alert.status === "Open") {
    return { word: "Open", tone: "attention" };
  }
  if (alert.closed?.outcome === "Explained") {
    return { word: "Closed: explained", tone: "neutral" };
  }
  if (alert.closed?.outcome === "Unexplained") {
    return { word: "Closed: not explained", tone: "neutral" };
  }
  return { word: alert.status, tone: "neutral" };
}

/** "Closed as explained" or "Closed as not explained", on the page of an alert. */
export function closingLabel(outcome: string): string {
  switch (outcome) {
    case "Explained":
      return "Closed as explained";
    case "Unexplained":
      return "Closed as not explained";
    default:
      return `Closed: ${outcome}`;
  }
}

/** The status of a suspicion record. */
export function recordStatus(status: string): { word: string; tone: StatusTone } {
  switch (status) {
    case "Open":
      return { word: "Open", tone: "attention" };
    case "Reported":
      return { word: "Reported", tone: "neutral" };
    case "NotReported":
      return { word: "Not reported", tone: "neutral" };
    default:
      return { word: status, tone: "neutral" };
  }
}

/** The filter Status of the list of alerts: the value in the address and what is sent. */
export const alertStatusFilters: { value: string; label: string; sent: string | undefined }[] = [
  { value: "Open", label: "Open", sent: "Open" },
  { value: "Closed", label: "Closed", sent: "Closed" },
  { value: "All", label: "All", sent: undefined },
];

/** The filter Status of the list of suspicion records. */
export const recordStatusFilters: { value: string; label: string; sent: string | undefined }[] = [
  { value: "All", label: "All", sent: undefined },
  { value: "Open", label: "Open", sent: "Open" },
  { value: "Reported", label: "Reported", sent: "Reported" },
  { value: "NotReported", label: "Not reported", sent: "NotReported" },
];

/** An amount with its currency, with the decimal places of the currency. */
export type Money = (amount: number, currency: string) => string;

export function useMoney(): Money {
  const currencies = useGetCurrenciesQuery();
  return (amount, currency) =>
    formatMoney(amount, currency, currencies.data?.find((item) => item.code === currency)?.decimalPlaces ?? 2);
}

type Detail = Record<string, unknown>;

function text(detail: Detail, key: string): string {
  const value = detail[key];
  return value === null || value === undefined ? "" : String(value);
}

function num(detail: Detail, key: string): number {
  return Number(detail[key] ?? 0);
}

/**
 * The alert in words, from its `detail`, as sentences: the first is what the list shows. An alert by hand is its note.
 * A rule the page does not know has no words; its detail is printed field by field.
 */
export function alertSentences(alert: Pick<MonitoringAlert, "rule" | "detail" | "note">, money: Money): string[] {
  const detail = alert.detail ?? {};
  switch (alert.rule) {
    case "PayerName": {
      const amount = `A deposit of ${money(num(detail, "amount"), text(detail, "currency"))}, value date ${text(detail, "valueDate")}`;
      return detail.payerName === null || detail.payerName === undefined
        ? [`${amount}, account ${text(detail, "payerAccount")}.`, "The bank gave no payer name."]
        : [
            `${amount}, was paid by "${text(detail, "payerName")}", account ${text(detail, "payerAccount")}.`,
            "That name does not hold the name on the approved record.",
          ];
    }
    case "ExpectedDeposits": {
      const expected = (detail.expected ?? {}) as Detail;
      const currency = text(expected, "currency");
      return [
        `${money(num(detail, "received"), currency)} came in from ${text(detail, "from")} to ${text(detail, "to")}, in ${num(detail, "deposits")} deposits.`,
        `That is more than ${num(detail, "percent")} % of the ${money(num(expected, "amount"), currency)} a year that submission ${text(detail, "submission")} expects.`,
      ];
    }
    case "InAndOut": {
      const currency = text(detail, "currency");
      return [
        `A withdrawal of ${money(num(detail, "amount"), currency)} was requested.`,
        `From ${text(detail, "from")} to ${text(detail, "to")}, ${money(num(detail, "paidIn"), currency)} came in (${num(detail, "deposits")} deposits) and ${money(num(detail, "paidOut"), currency)} was asked out (${num(detail, "withdrawals")} withdrawals).`,
        `The smaller is at least ${num(detail, "percent")} % of the larger.`,
      ];
    }
    case "NewPayee":
      return [
        `A withdrawal was requested on ${text(detail, "requestedOn")} to a bank account that was verified on ${text(detail, "verifiedOn")}, fewer than ${num(detail, "days")} days before.`,
      ];
    case "OwnerChange":
      return [`A transfer of securities ${text(detail, "direction") === "Out" ? "out" : "in"} says that the beneficial owner changes.`];
    case "RaisedByPerson":
      return alert.note ? [alert.note] : [];
    default:
      return [];
  }
}

/** The one more line of some rules. */
export function extraLines(alert: Pick<MonitoringAlert, "rule" | "detail">): string[] {
  const detail = alert.detail ?? {};
  switch (alert.rule) {
    case "PayerName":
      return [
        `Earlier deposits from this payer: ${num(detail, "earlierDeposits")}.`,
        ...(detail.firstPaymentLinkOpen === true ? ["A link by first payment was open at that moment."] : []),
      ];
    case "ExpectedDeposits":
    case "InAndOut":
      return detail.complete === false ? ["An amount had no exchange rate and is left out of the sum."] : [];
    default:
      return [];
  }
}

/** What a rule cannot tell (R7, R10 to R14), one sentence under the words of an alert. */
export function cannotTell(rule: string): string | null {
  switch (rule) {
    case "PayerName":
      return "The rule compares two texts. It does not say whose account paid.";
    case "ExpectedDeposits":
      return "The rule adds deposits up and compares them with what the record expects.";
    case "InAndOut":
      return "The rule reads amounts and days. It does not know that the money that leaves is the money that came.";
    case "NewPayee":
      return "The rule counts days between two dates.";
    case "OwnerChange":
      return "The flag is what the person who requested the transfer said.";
    default:
      return null;
  }
}

/** The line under the rule in a list: the first sentence of its words, or the first 200 characters of the note. */
export function alertSummary(alert: Pick<MonitoringAlert, "rule" | "detail" | "note">, money: Money): string {
  if (alert.rule === "RaisedByPerson") {
    const note = alert.note ?? "";
    return note.length > 200 ? `${note.slice(0, 200)}…` : note;
  }
  return alertSentences(alert, money)[0] ?? "";
}
