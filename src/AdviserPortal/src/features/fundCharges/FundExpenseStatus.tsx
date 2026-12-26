import { StatusBadge } from "@/components/portal";
import type { FundExpense } from "@/features/fundCharges/fundChargesApi";
import { expenseStatusWords } from "@/features/fundCharges/fundChargeText";

/** The status of an expense: a tone only on one that waits for a second person. */
export function FundExpenseStatus({ expense }: { expense: FundExpense }) {
  const words = expenseStatusWords[expense.status] ?? expense.status;
  if (expense.status === "Proposed") {
    return <StatusBadge status={words} tone="attention" />;
  }
  return expense.stopped ? (
    <>
      {`${words}, stopped after `}
      <span className="whitespace-nowrap">{expense.stopped.lastDay}</span>
    </>
  ) : (
    <>{words}</>
  );
}
