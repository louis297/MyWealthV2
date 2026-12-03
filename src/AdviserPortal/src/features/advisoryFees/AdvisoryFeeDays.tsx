import { useState } from "react";
import { Link } from "react-router";
import { FilterBar, Muted, recordLinkClass, SelectField, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type AdvisoryFeeAccrual, useGetAdvisoryFeeAccrualsQuery } from "@/features/advisoryFees/advisoryFeesApi";
import { Pager } from "@/shared/components/Pager";
import { formatMoney } from "@/shared/format/money";

function BillingCell({ row, accountId }: { row: AdvisoryFeeAccrual; accountId: string }) {
  if (row.chargeId) {
    return (
      <Link to={`/accounts/${accountId}/advisory-fee/charges/${row.chargeId}`} className={recordLinkClass}>
        Billed
      </Link>
    );
  }
  if (row.billable) {
    return <span>Not billed yet</span>;
  }
  return (
    <div className="flex flex-col">
      <span>Never billed</span>
      <span className="text-muted-foreground text-xs">Accrued before the account was closed. It is not charged.</span>
    </div>
  );
}

/**
 * FA22, FA23: the daily amounts of an account, 20 to a page, the newest day first. With `chargeId` the days of one
 * charge, without the Billing column and its filter.
 */
export function AdvisoryFeeDays({
  accountId,
  currency,
  decimalPlaces,
  chargeId,
}: {
  accountId: string;
  currency: string;
  decimalPlaces: number | undefined;
  chargeId?: string;
}) {
  const [page, setPage] = useState(1);
  const [billed, setBilled] = useState("");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const { data } = useGetAdvisoryFeeAccrualsQuery({
    accountId,
    page,
    chargeId,
    billed: billed === "" ? undefined : billed === "true",
    from: from || undefined,
    to: to || undefined,
  });
  const rows = data?.items ?? [];

  return (
    <div className="flex flex-col gap-3">
      {chargeId ? null : (
        <FilterBar>
          <div className="w-40">
            <SelectField
              id="advisory-days-billing"
              label="Billing"
              value={billed}
              onChange={(event) => {
                setBilled(event.target.value);
                setPage(1);
              }}
            >
              <SelectItem value="">All</SelectItem>
              <SelectItem value="true">Billed</SelectItem>
              <SelectItem value="false">Not billed</SelectItem>
            </SelectField>
          </div>
          <TextField
            id="advisory-days-from"
            label="From"
            type="date"
            value={from}
            onChange={(event) => {
              setFrom(event.target.value);
              setPage(1);
            }}
          />
          <TextField
            id="advisory-days-to"
            label="To"
            type="date"
            value={to}
            onChange={(event) => {
              setTo(event.target.value);
              setPage(1);
            }}
          />
        </FilterBar>
      )}
      {data && rows.length === 0 ? <Muted>No day has been accrued on this account yet.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label={chargeId ? "Days of this charge" : "Daily amounts"}>
            <TableHeader>
              <TableRow>
                <TableHead>Day</TableHead>
                <TableHead numeric>Value</TableHead>
                <TableHead numeric>Rate a year</TableHead>
                <TableHead numeric>Amount</TableHead>
                {chargeId ? null : <TableHead>Billing</TableHead>}
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.map((row) => (
                <TableRow key={row.date}>
                  <TableCell>
                    <Link to={`/accounts/${accountId}/valuation?date=${row.date}`} className={recordLinkClass}>
                      {row.date}
                    </Link>
                  </TableCell>
                  <TableCell numeric>
                    {formatMoney(row.value, currency, decimalPlaces)}
                    {row.complete ? null : (
                      <span className="text-muted-foreground block text-xs">
                        Incomplete valuation: a holding had no price on this day, so the fee was worked out on the rest.
                      </span>
                    )}
                  </TableCell>
                  <TableCell numeric>
                    <Link to={`/fees/advisory/${row.scheduleId}`} className={recordLinkClass}>
                      {`${row.ratePercent}%`}
                    </Link>
                  </TableCell>
                  <TableCell numeric>{row.amount.toFixed(8)}</TableCell>
                  {chargeId ? null : (
                    <TableCell>
                      <BillingCell row={row} accountId={accountId} />
                    </TableCell>
                  )}
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={setPage} />
    </div>
  );
}
