import type { FundExpense } from "@/features/fundCharges/fundChargesApi";
import { formatAmount } from "@/shared/format/money";

// adviser-portal-fund-charges "Amounts and words". Every figure is a field of a read: nothing is added or rounded here.

/** The rate as the server sent it. */
export const rateText = (percent: number) => `${percent}% a year`;

/** An accrued amount, with the 8 decimals the server keeps. */
export const accruedText = (amount: number) => formatAmount(amount, 8);

export const fundChargeKindWords: Record<string, string> = { ManagementFee: "Management fee", Expense: "Expense" };

/** What a fee leg of a Transaction is for, by the kind the server sends. */
export const feeKindWords: Record<string, string> = {
  Brokerage: "Trade fee",
  Advisory: "Advisory fee",
  Management: "Management fee",
  FundExpense: "Fund expense",
};

export const rateStateWords: Record<string, string> = { InEffect: "In effect", Pending: "Not yet in effect" };

export const paymentStatusWords: Record<string, string> = {
  AwaitingCash: "Waiting for cash in the fund",
  AwaitingPayment: "Payment sent to the bank",
  PaymentFailed: "Payment failed",
  Paid: "Paid",
};

export const paymentFailureWords: Record<string, string> = {
  NoBankAccount: "A bank account is missing",
  PaymentRejected: "The bank rejected the payment",
  PaymentReturned: "The payment came back",
};

/** What a payment or an accrual is of: "Management fee", or the name of the expense. */
export const chargeName = (item: { kind: string; fundExpenseName: string | null }) =>
  item.fundExpenseName ?? fundChargeKindWords[item.kind] ?? item.kind;

export const expenseStatusWords: Record<string, string> = { Proposed: "Proposed, waits for a second person", Approved: "Approved" };

/** The days an expense accrues for. A stop keeps the first last day in `to`. */
export const expenseDays = ({ from, to, lastDay, stopped }: Pick<FundExpense, "from" | "to" | "lastDay" | "stopped">) =>
  stopped ? `${from} to ${lastDay}, of ${to}` : `${from} to ${to}`;
