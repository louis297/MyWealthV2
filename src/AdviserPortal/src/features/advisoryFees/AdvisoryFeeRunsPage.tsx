import { useState } from "react";
import { Link } from "react-router";
import { Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type AdvisoryFeeRun, useGetAdvisoryFeeRunsQuery } from "@/features/advisoryFees/advisoryFeesApi";
import { advisoryRunsForbidden, advisoryRunsNote } from "@/features/advisoryFees/advisoryFeeText";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { FeesTabs } from "@/features/fees/FeesTabs";
import { FailedCount } from "@/features/interest/InterestRunsPage";
import { triggerLabel } from "@/features/interest/interestText";
import { problemStatus } from "@/features/statementLines/statementLineLabels";
import { Pager } from "@/shared/components/Pager";
import { formatMoney } from "@/shared/format/money";

type AmountField = "amount" | "chargedAmount" | "collectedAmount";

/** FA15: "842.46 NZD, 12.00 USD" from the totals of a run. */
export function useRunTotals() {
  const currencies = useGetCurrenciesQuery();
  const places = (code: string) => currencies.data?.find((item) => item.code === code)?.decimalPlaces ?? 2;
  return {
    money: (value: number, currency: string) => formatMoney(value, currency, places(currency)),
    text: (run: AdvisoryFeeRun, field: AmountField) =>
      run.totals.map((total) => formatMoney(total[field], total.currency, places(total.currency))).join(", "),
  };
}

const filters = [
  { label: "Daily runs", trigger: "Scheduled,Manual" },
  { label: "Account closures", trigger: "AccountClosure" },
  { label: "All", trigger: undefined },
] as const;

/** A count with the amounts per currency under it (FA15). */
function CountWithAmounts({ count, amounts }: { count: number; amounts: string }) {
  return (
    <div className="flex flex-col">
      <span>{count}</span>
      {amounts ? <span className="text-xs text-muted-foreground">{amounts}</span> : null}
    </div>
  );
}

/** FA15–FA17: a TenantAdmin's list of the firm's advisory fee runs. No start button: the platform team starts runs. */
export function AdvisoryFeeRunsPage() {
  const [page, setPage] = useState(1);
  const [filter, setFilter] = useState(0);
  const { data, error } = useGetAdvisoryFeeRunsQuery({ page, trigger: filters[filter].trigger });
  const totals = useRunTotals();

  return (
    <Page>
      <PageHeading title="Fees" />
      <FeesTabs />
      {problemStatus(error) === 403 ? (
        <Muted>{advisoryRunsForbidden}</Muted>
      ) : (
        <>
          <Muted>{advisoryRunsNote}</Muted>
          <div className="flex gap-2" role="group" aria-label="Show">
            {filters.map((option, index) => (
              <Button
                key={option.label}
                type="button"
                size="sm"
                variant={index === filter ? "default" : "outline"}
                aria-pressed={index === filter}
                onClick={() => {
                  setFilter(index);
                  setPage(1);
                }}
              >
                {option.label}
              </Button>
            ))}
          </div>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Advisory fee runs">
                <TableHeader>
                  <TableRow>
                    <TableHead>Through</TableHead>
                    <TableHead>Trigger</TableHead>
                    <TableHead numeric>Accounts</TableHead>
                    <TableHead numeric>Failed</TableHead>
                    <TableHead numeric>Days accrued</TableHead>
                    <TableHead numeric>Charged</TableHead>
                    <TableHead numeric>Collected</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {(data?.items ?? []).map((run) => (
                    <TableRow key={run.id}>
                      <TableCell>
                        <Link to={`/fees/advisory-runs/${run.id}`} className={recordLinkClass}>
                          {run.throughDate}
                        </Link>
                      </TableCell>
                      <TableCell>
                        <div className="flex flex-col">
                          <span>{triggerLabel(run.trigger)}</span>
                          {run.trigger === "AccountClosure" && run.accountId ? (
                            <Link to={`/accounts/${run.accountId}`} className={recordLinkClass}>
                              View the account
                            </Link>
                          ) : null}
                        </div>
                      </TableCell>
                      <TableCell numeric>{run.accountsProcessed}</TableCell>
                      <TableCell numeric>
                        <FailedCount count={run.accountsFailed} />
                      </TableCell>
                      <TableCell numeric>
                        <div className="flex flex-col">
                          <span>{run.daysAccrued}</span>
                          {run.daysIncomplete > 0 ? (
                            <span className="text-xs text-muted-foreground">{`${run.daysIncomplete} incomplete`}</span>
                          ) : null}
                        </div>
                      </TableCell>
                      <TableCell numeric>
                        <CountWithAmounts count={run.chargesCreated} amounts={totals.text(run, "chargedAmount")} />
                      </TableCell>
                      <TableCell numeric>
                        <CountWithAmounts count={run.collectionsPosted} amounts={totals.text(run, "collectedAmount")} />
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={setPage} />
        </>
      )}
    </Page>
  );
}
