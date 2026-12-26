import { formatAmount } from "@/shared/format/money";

// adviser-portal-fund-charges "Amounts and words". Every figure is a field of a read: nothing is added or rounded here.

/** The rate as the server sent it. */
export const rateText = (percent: number) => `${percent}% a year`;

/** An accrued amount, with the 8 decimals the server keeps. */
export const accruedText = (amount: number) => formatAmount(amount, 8);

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
  item.kind === "ManagementFee" ? "Management fee" : (item.fundExpenseName ?? "Expense");
