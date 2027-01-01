import { Link } from "react-router";
import { FilterBar, Muted, recordLinkClass, SelectField, StatusBadge, TextField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { formatUnitPrice, useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import {
  type ManagedFundDetail,
  type UnitPricePricingError,
  type UnitPriceSummary,
  useGetUnitPricesQuery,
} from "@/features/managedFunds/managedFundsApi";
import { NoUnit } from "@/features/managedFunds/NoUnit";
import { formatMove, holdReasonText, priceStatusWords } from "@/features/managedFunds/unitPriceText";
import { formatUnits } from "@/features/managedFunds/units";
import { useListParams } from "@/features/managedFunds/useListParams";
import { differenceText, errorStatusWords } from "@/features/pricingErrors/pricingErrorText";
import { Pager } from "@/shared/components/Pager";
import { ValueChart } from "@/shared/components/ValueChart";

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
      {data?.items.some((item) => item.pricingError !== null) ? (
        <Muted>
          Some of these prices are named in a pricing error. A published price is never changed; the correct price is on the pricing
          error.
        </Muted>
      ) : null}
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

/** adviser-portal-fund-pricing-errors PE25: what a pricing error says of the day, as a link to it. */
function ErrorOfDay({ error, base }: { error: UnitPricePricingError; base: string }) {
  return (
    <Link to={`${base}/pricing-errors/${error.id}`} className={recordLinkClass}>
      <span className="block">{`Correct price ${formatUnitPrice(error.correctPrice)} (${differenceText(error.errorPercent)})`}</span>
      <span className="block text-xs">{errorStatusWords[error.status] ?? error.status}</span>
    </Link>
  );
}

/** adviser-portal-fund-pricing-errors PE2: the pricing errors of the fund, and the check of its past prices. */
function PricingErrorLinks({ fund, base }: { fund: ManagedFundDetail; base: string }) {
  const open = fund.unit?.openPricingErrors ?? 0;
  return (
    <div className="flex flex-wrap gap-x-6 gap-y-1 text-sm">
      <p>
        <Link to={`${base}/pricing-errors`} className={recordLinkClass}>Pricing errors</Link>
        {open > 0 ? <span className="ml-2 text-muted-foreground">{`${open} open`}</span> : null}
      </p>
      <p><Link to={`${base}/price-checks`} className={recordLinkClass}>Check past prices</Link></p>
    </div>
  );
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
                  <TableHead>Pricing error</TableHead>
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
                    <TableCell>{item.pricingError ? <ErrorOfDay error={item.pricingError} base={base} /> : null}</TableCell>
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

/** adviser-portal-managed-funds "Unit prices" (FU15, FU17, FU18; adviser-portal-fund-pricing-errors PE2, PE25; adviser-portal-fund-update UP33). */
export function UnitPricesTab() {
  const { fund, base } = useFundPage();
  if (!fund.unit) {
    return <NoUnit />;
  }
  return (
    <div className="flex flex-col gap-4">
      <PricingErrorLinks fund={fund} base={base} />
      <PriceChart fund={fund} />
      <p className="text-sm">
        <Link to={`${base}/fund-updates/returns`} className={recordLinkClass}>Returns of the fund</Link>
      </p>
      <PriceTable fund={fund} base={base} />
    </div>
  );
}
