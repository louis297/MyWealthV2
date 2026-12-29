import type { StatusTone } from "@/components/portal";
import type { DealingInstruction } from "@/features/unitDealing/unitDealingApi";
import { formatUnitPrice } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";

// adviser-portal-fund-dealing "Words".

export const formWords: Record<string, string> = {
  Units: "A number of units",
  Amount: "An amount of money",
  All: "All the units",
};

export const kindWords: Record<string, string> = { Application: "Application", Redemption: "Redemption" };

export const statusWords: Record<string, string> = {
  Waiting: "Waiting for its price",
  Dealt: "Dealt",
  Cancelled: "Cancelled",
  Rejected: "Rejected",
};

type Money = (value: number, currency: string) => string;

/** A dealt redemption whose money the fund has not paid yet. An application is paid for when it is dealt. */
export const moneyOnItsWay = (item: DealingInstruction) => item.kind === "Redemption" && item.status === "Dealt" && !item.settled;

export const instructionStatus = (item: DealingInstruction) =>
  moneyOnItsWay(item) ? "Dealt, the money has not arrived" : (statusWords[item.status] ?? item.status);

/** Nothing of a waiting instruction waits for a person, so it has no tone of its own. */
export function instructionTone(item: DealingInstruction): StatusTone {
  if (item.status === "Rejected") {
    return "failed";
  }
  return item.status !== "Dealt" ? "neutral" : moneyOnItsWay(item) ? "progress" : "done";
}

/** What was asked for: the amount of an application; the units, the amount or all the units of a redemption. */
export function askedFor(item: DealingInstruction, money: Money): string {
  if (item.form === "All") {
    return formWords.All;
  }
  if (item.requestedUnits !== null) {
    return `${formatUnits(item.requestedUnits)} units`;
  }
  return item.requestedAmount === null ? "" : money(item.requestedAmount, item.currency);
}

/** What it was dealt at; null until then. */
export function dealOf(item: DealingInstruction, money: Money): string | null {
  return item.units === null || item.price === null || item.amount === null
    ? null
    : `${formatUnits(item.units)} units at ${formatUnitPrice(item.price)}, ${money(item.amount, item.currency)}`;
}

/** Why an instruction was rejected (fund-dealing R20). */
export function rejectedWords(item: DealingInstruction): string | null {
  if (item.rejectedReason !== "NoUnits") {
    return item.rejectedReason;
  }
  return item.kind === "Application" ? "The amount buys no unit at the price of the day." : "The account held no unit when it was dealt.";
}

export const directionWords: Record<string, string> = {
  Applications: "Applications: the client money account pays the fund",
  Redemptions: "Redemptions: the fund pays the client money account",
  // adviser-portal-fund-pricing-errors PE33.
  Compensation: "Compensation: the fund pays the client money account",
};

export const settlementStatusWords: Record<string, string> = {
  AwaitingCash: "Waiting for cash in the fund",
  AwaitingPayment: "Payment sent to the bank",
  AwaitingReceipt: "Paid, not yet received",
  PaymentFailed: "Payment failed",
  Completed: "Completed",
};

export const settlementFailureWords: Record<string, string> = {
  NoBankAccount: "A bank account is missing",
  PaymentRejected: "The bank rejected the payment",
  PaymentReturned: "The payment came back",
};

/** The two statuses that wait for a TenantAdmin have the one tone of the pages of a fund. */
export const settlementTone = (status: string): StatusTone =>
  status === "AwaitingCash" || status === "PaymentFailed" ? "attention" : status === "Completed" ? "done" : "neutral";
