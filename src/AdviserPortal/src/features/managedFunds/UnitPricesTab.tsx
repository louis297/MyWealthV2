import { Link } from "react-router";
import { FilterBar, Muted, recordLinkClass, SelectField, StatusBadge, TextField } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { formatUnitPrice, noUnitSentence, useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { type ManagedFundDetail, type UnitPriceSummary, useGetUnitPricesQuery } from "@/features/managedFunds/managedFundsApi";
import { formatMove, holdReasonText, priceStatusWords } from "@/features/managedFunds/unitPriceText";
import { formatUnits } from "@/features/managedFunds/units";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { ValueChart } from "@/shared/components/ValueChart";
import { cn } from "cn";

/** FU17: the newest 100 published prices, oldest to newest. */
function PriceChart({ fund }: { fund: ManagedFundDetail }) {
  const { data } = useGetUnitPricesQuery({ fundId: fund.id, status: "Published", pageSize: 100 });
  const points = (data?.items ?? [])
    .filter((item) => item.price !== null)
    .map((item) => ({ date: item.date, value: item.price! }))
    .reverse();
  const last = points.at(-1);
  return last && points.length > 1 ? (
    <div className="flex flex-col gap-2">
      <ValueChart
        title="Unit price"
        currency={fund.baseCurrency}
        decimalPlaces={4}
        points={points}
        header={{ label: "Unit price", value: `${formatUnitPrice(last.value)} ${fund.baseCurrency}`, note: `for ${last.date}` }}
      />
      <Muted>The newest 100 published prices.</Muted>
    </div>
  ) : null;
}

/** FU18: the price that was worked out, where it says more than the price does. */
const workedOut = (item: UnitPriceSummary) =>
  item.workedOutPrice !== null && (item.status !== "Published" || item.workedOutPrice !== item.price) ? formatUnitPrice(item.workedOutPrice) : null;

function PriceStatus({ status }: { status: string }) {
  const words = priceStatusWords[status] ?? status;
  return status === "Held" ? <StatusBadge status={words} tone="attention" /> : <>{words}</>;
}

function PriceTable({ fund, base }: { fund: ManagedFundDetail; base: string }) {
  const { amount } = useMoney();
  const { page, value, change, goTo } = useListParams();
  const [status, from, to] = [value("status"), value("from"), value("to")];
  const { data, isError } = useGetUnitPricesQuery({ fundId: fund.id, status, from, to, page, pageSize: 20 });

  return (
    <>
      <FilterBar>
        <SelectField id="unit-prices-status" label="Status" value={status} onChange={(event) => change({ status: event.target.value })}>
          <SelectItem value="">All</SelectItem>
          {Object.entries(priceStatusWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
        </SelectField>
        <TextField id="unit-prices-from" width="short" type="date" label="From" value={from} onChange={(event) => change({ from: event.target.value })} />
        <TextField id="unit-prices-to" width="short" type="date" label="To" value={to} onChange={(event) => change({ to: event.target.value })} />
      </FilterBar>
      {!data ? (
        <Muted>{isError ? "The unit prices could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{status || from || to ? "No pricing day matches these filters." : "No pricing day of this fund is priced yet."}</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Unit prices">
              <TableHeader>
                <TableRow>
                  <TableHead>Pricing day</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead numeric>Price</TableHead>
                  <TableHead numeric>Worked out</TableHead>
                  <TableHead numeric>Move</TableHead>
                  <TableHead numeric>Net asset value</TableHead>
                  <TableHead numeric>Units on issue</TableHead>
                  <TableHead>Why it was held</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((item) => (
                  <TableRow key={item.date}>
                    <TableCell>
                      <Link to={`${base}/unit-prices/${item.date}`} className={recordLinkClass}>{item.date}</Link>
                    </TableCell>
                    <TableCell>
                      <PriceStatus status={item.status} />
                    </TableCell>
                    <TableCell numeric>{item.status === "Published" && item.price !== null ? formatUnitPrice(item.price) : null}</TableCell>
                    <TableCell numeric>{workedOut(item)}</TableCell>
                    <TableCell numeric>{item.movePercent === null ? null : formatMove(item.movePercent)}</TableCell>
                    <TableCell numeric>{amount(item.netAssetValue, item.currency)}</TableCell>
                    <TableCell numeric>{formatUnits(item.unitsOnIssue)}</TableCell>
                    <TableCell className="min-w-56 whitespace-normal">
                      {item.holdReasons.map((reason) => <span key={reason} className="block text-xs">{holdReasonText(reason)}</span>)}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </>
  );
}

/** adviser-portal-managed-funds "Unit prices" (FU15, FU17, FU18). */
export function UnitPricesTab() {
  const { fund, base, mayChange } = useFundPage();
  if (!fund.unit) {
    return (
      <div className="flex flex-col items-start gap-3">
        <Muted>{noUnitSentence}</Muted>
        {mayChange ? (
          <Link to={`${base}/unit/new`} className={cn(buttonVariants({ size: "sm" }))}>
            Set up the units
          </Link>
        ) : null}
      </div>
    );
  }
  return (
    <div className="flex flex-col gap-4">
      <PriceChart fund={fund} />
      <PriceTable fund={fund} base={base} />
    </div>
  );
}
