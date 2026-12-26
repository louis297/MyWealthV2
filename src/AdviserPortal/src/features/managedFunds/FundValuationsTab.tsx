import { Link } from "react-router";
import { CheckField, FilterBar, Muted, recordLinkClass, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useMoney, waitsClass } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { useGetFundValuationsQuery } from "@/features/managedFunds/managedFundsApi";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { utcDate } from "@/shared/time/days";

/** adviser-portal-managed-funds "Valuation" (FU11): the stored days of the fund, newest first. */
export function FundValuationsTab() {
  const { fund, base } = useFundPage();
  const { amount } = useMoney();
  const { page, value, change, goTo } = useListParams();
  const [from, to, complete] = [value("from"), value("to"), value("complete") === "false" ? "false" : ""];
  const { data, isError } = useGetFundValuationsQuery({ fundId: fund.id, from, to, complete, page, pageSize: 20 });
  const filtered = from !== "" || to !== "" || complete !== "";

  return (
    <div className="flex flex-col gap-4">
      <FilterBar>
        <TextField id="fund-valuations-from" width="short" type="date" label="From" value={from} onChange={(event) => change({ from: event.target.value })} />
        <TextField id="fund-valuations-to" width="short" type="date" label="To" value={to} onChange={(event) => change({ to: event.target.value })} />
        <CheckField checked={complete === "false"} onChange={(event) => change({ complete: event.target.checked ? "false" : "" })}>
          Incomplete days only
        </CheckField>
      </FilterBar>
      {!data ? (
        <Muted>{isError ? "The fund valuations could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>
          {filtered
            ? "No day matches these filters."
            : `This fund is not valued yet.${fund.startDate > utcDate() ? ` Its first day is ${fund.startDate}.` : ""}`}
        </Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Fund valuations">
              <TableHeader>
                <TableRow>
                  <TableHead>Day</TableHead>
                  <TableHead numeric>Assets</TableHead>
                  <TableHead numeric>Liabilities</TableHead>
                  <TableHead numeric>Net asset value</TableHead>
                  <TableHead />
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((day) => (
                  <TableRow key={day.date}>
                    <TableCell>
                      <Link to={`${base}/valuations/${day.date}`} className={recordLinkClass}>{day.date}</Link>
                    </TableCell>
                    <TableCell numeric>{amount(day.assets, day.baseCurrency)}</TableCell>
                    <TableCell numeric>{amount(day.liabilities, day.baseCurrency)}</TableCell>
                    <TableCell numeric>{amount(day.netAssetValue, day.baseCurrency)}</TableCell>
                    <TableCell className={waitsClass}>{day.complete ? null : `Incomplete (${day.incompleteLines})`}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </div>
  );
}
