import { Link } from "react-router";
import { CheckField, FilterBar, Muted, recordLinkClass, Section, SelectField, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type FundChargeAccrual, useGetFundChargeAccrualsQuery, useGetFundExpensesQuery } from "@/features/fundCharges/fundChargesApi";
import { accruedText, chargeName, rateText } from "@/features/fundCharges/fundChargeText";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";

function AccrualTable({ accruals }: { accruals: FundChargeAccrual[] }) {
  const { fund, base } = useFundPage();
  const { amount } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Accruals by the day">
          <TableHeader>
            <TableRow>
              <TableHead>Day</TableHead>
              <TableHead>Charge</TableHead>
              <TableHead numeric>Assets of the day</TableHead>
              <TableHead numeric>Rate</TableHead>
              <TableHead numeric>Amount</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {accruals.map((accrual) => (
              <TableRow key={`${accrual.date} ${accrual.fundExpenseId ?? accrual.kind}`}>
                <TableCell>
                  <Link to={`${base}/valuations/${accrual.date}`} className={recordLinkClass}>{accrual.date}</Link>
                </TableCell>
                <TableCell>{chargeName(accrual)}</TableCell>
                <TableCell numeric>{accrual.base === null ? null : amount(accrual.base, fund.baseCurrency)}</TableCell>
                <TableCell numeric>{accrual.ratePercent === null ? null : rateText(accrual.ratePercent)}</TableCell>
                <TableCell numeric>{accruedText(accrual.amount)}</TableCell>
                <TableCell>{accrual.complete ? null : "On a value with something left out"}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-fund-charges "The accruals by the day" (FC14). The filters and the page are in the address. */
export function FundChargeAccrualsPage() {
  const { fund, base } = useFundPage();
  const { page, value, change, goTo } = useListParams();
  const [kind, fundExpenseId, complete, from, to] = ["kind", "fundExpenseId", "complete", "from", "to"].map(value);
  const { data, isError } = useGetFundChargeAccrualsQuery({
    fundId: fund.id, kind: kind || undefined, fundExpenseId: fundExpenseId || undefined, complete: complete || undefined, from: from || undefined,
    to: to || undefined, page, pageSize: 20,
  });
  const listed = useGetFundExpensesQuery({ fundId: fund.id, pageSize: 100 }).data?.items ?? [];
  // The expense of the address may not be in the list, or the list may not be read yet: the select still names it.
  const expenses = fundExpenseId && !listed.some((expense) => expense.id === fundExpenseId)
    ? [...listed, { id: fundExpenseId, name: data?.items[0]?.fundExpenseName ?? "One expense" }]
    : listed;
  const filtered = [kind, fundExpenseId, complete, from, to].some(Boolean);

  return (
    <Section title="Accruals by the day">
      <FilterBar>
        <SelectField
          id="accruals-charge" label="Charge" value={fundExpenseId || kind}
          onChange={({ target }) =>
            change(target.value === "ManagementFee" ? { kind: target.value, fundExpenseId: "" } : { kind: "", fundExpenseId: target.value })
          }
        >
          <SelectItem value="">All</SelectItem>
          <SelectItem value="ManagementFee">Management fee</SelectItem>
          {expenses.map((expense) => <SelectItem key={expense.id} value={expense.id}>{expense.name}</SelectItem>)}
        </SelectField>
        <TextField id="accruals-from" width="short" type="date" label="From" value={from} onChange={(event) => change({ from: event.target.value })} />
        <TextField id="accruals-to" width="short" type="date" label="To" value={to} onChange={(event) => change({ to: event.target.value })} />
        <CheckField checked={complete === "false"} onChange={(event) => change({ complete: event.target.checked ? "false" : "" })}>
          Only days with something left out
        </CheckField>
      </FilterBar>
      {!data ? <Muted>{isError ? "The accruals could not be read." : "Loading…"}</Muted> : null}
      {data?.items.length === 0 ? <Muted>{filtered ? "No accrual is in this filter." : "Nothing is accrued yet."}</Muted> : null}
      {data && data.items.length > 0 ? <AccrualTable accruals={data.items} /> : null}
      {data ? <Pager page={page} pageSize={20} totalCount={data.totalCount} onPage={goTo} /> : null}
      <Muted>
        An accrual is written once and never changed. A day accrued on a value with something left out is not worked out again.
      </Muted>
      <p className="text-sm"><Link to={`${base}/charges`} className={recordLinkClass}>All charges</Link></p>
    </Section>
  );
}
