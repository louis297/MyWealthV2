import { Link } from "react-router";
import { FilterBar, Muted, recordLinkClass, Section, SelectField } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type FundExpense, useGetFundExpensesQuery } from "@/features/fundCharges/fundChargesApi";
import { accruedText, expenseDays } from "@/features/fundCharges/fundChargeText";
import { FundExpenseStatus } from "@/features/fundCharges/FundExpenseStatus";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";

function ExpenseTable({ expenses, base }: { expenses: FundExpense[]; base: string }) {
  const { amount } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Expenses">
          <TableHeader>
            <TableRow>
              <TableHead>Name</TableHead>
              <TableHead numeric>Amount</TableHead>
              <TableHead>Days</TableHead>
              <TableHead numeric>A day</TableHead>
              <TableHead>Status</TableHead>
              <TableHead numeric>Accrued</TableHead>
              <TableHead numeric>Paid</TableHead>
              <TableHead numeric>To pay now</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {expenses.map((expense) => (
              <TableRow key={expense.id}>
                <TableCell className="min-w-32 whitespace-normal">
                  <Link to={`${base}/charges/expenses/${expense.id}`} className={recordLinkClass}>{expense.name}</Link>
                </TableCell>
                <TableCell numeric>{amount(expense.amount, expense.currency)}</TableCell>
                <TableCell className="min-w-32 whitespace-normal">{expenseDays(expense)}</TableCell>
                <TableCell numeric>{accruedText(expense.dailyAmount)}</TableCell>
                <TableCell className="min-w-36 whitespace-normal"><FundExpenseStatus expense={expense} /></TableCell>
                <TableCell numeric>{accruedText(expense.accruedAmount)}</TableCell>
                <TableCell numeric>{amount(expense.paidAmount, expense.currency)}</TableCell>
                <TableCell numeric>{amount(expense.payableAmount, expense.currency)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-fund-charges "Expenses" (FC5). The filter and the page of this table are in the address of the tab. */
export function FundExpensesSection() {
  const { fund, base, mayChange } = useFundPage();
  const { page, value, change, goTo } = useListParams();
  const status = value("status");
  const { data, isError } = useGetFundExpensesQuery({ fundId: fund.id, status: status || undefined, page, pageSize: 20 });

  return (
    <Section
      title="Expenses"
      actions={mayChange ? (
        <Link to={`${base}/charges/expenses/new`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>New expense</Link>
      ) : null}
    >
      <Muted>
        An expense is a cost of running this fund, spread evenly over its days. One person enters it and another approves it. It is
        paid back to the firm when a person asks, up to what has accrued.
      </Muted>
      <FilterBar>
        <SelectField id="expense-status" label="Status" value={status} onChange={(event) => change({ status: event.target.value })}>
          <SelectItem value="">All</SelectItem>
          <SelectItem value="Proposed">Proposed</SelectItem>
          <SelectItem value="Approved">Approved</SelectItem>
        </SelectField>
      </FilterBar>
      {!data ? <Muted>{isError ? "The expenses could not be read." : "Loading…"}</Muted> : null}
      {data?.items.length === 0 ? <Muted>{status ? "No expense has this status." : "This fund has no expense."}</Muted> : null}
      {data && data.items.length > 0 ? <ExpenseTable expenses={data.items} base={base} /> : null}
      {data ? <Pager page={page} pageSize={20} totalCount={data.totalCount} onPage={goTo} /> : null}
    </Section>
  );
}
