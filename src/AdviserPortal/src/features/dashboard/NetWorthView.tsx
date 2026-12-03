import { type ReactNode, useState } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { ByCurrencyTable } from "@/features/dashboard/ByCurrencyTable";
import type { NetWorth } from "@/features/dashboard/dashboardApi";
import { EntryValue, entryAmounts, hasFolded, orderEntries, PartsLine, type Places } from "@/features/dashboard/foldedEntry";
import { notFoldedReason } from "@/features/dashboard/valuationText";
import { ShareBar } from "@/shared/components/ShareBar";
import { formatAmount, formatMoney } from "@/shared/format/money";
import { formatShare, shareFraction } from "@/shared/format/share";

/** NP11: By customer opens with this many rows. */
const firstRows = 10;

/** What the three breakdowns share: the read, the decimal places and the reporting currency. */
type Context = { data: NetWorth; places: Places; reporting: string; shares: boolean };

/**
 * The tables of the Dashboard under its first row (adviser-portal-dashboard-net-worth-parts "Layout", rows 2 to 4):
 * By currency, then By customer and Top holdings side by side from the `xl` breakpoint, then By account type. The two
 * figures of D24 are the two lines of the net worth card. Every amount is written with the decimal places of its
 * currency (work first WF14), and every value in the reporting currency is one the server sent (NP16).
 */
export function NetWorthView({ data }: { data: NetWorth }) {
  const catalogue = useGetCurrenciesQuery();
  const places: Places = (code) => catalogue.data?.find((currency) => currency.code === code)?.decimalPlaces;
  // NP12, NP13: no share of a total of 0 or below.
  const context: Context = { data, places, reporting: data.folded.currency, shares: data.folded.total > 0 };

  return (
    <div className="flex flex-col gap-6">
      <Section title="By currency">
        {data.currencies.length === 0 ? <Muted>No balances.</Muted> : <ByCurrencyTable data={data} />}
      </Section>
      <div className="grid gap-6 xl:grid-cols-2">
        <ByCustomer {...context} />
        <TopHoldings {...context} />
      </div>
      <ByAccountType {...context} />
    </div>
  );
}

/** NP7–NP11: one value per customer, the largest first, with the first 10 rows. */
function ByCustomer({ data, places, reporting }: Context) {
  const [showAll, setShowAll] = useState(false);
  // NP10: the largest value first, then by name and id; the server sends the customers by name.
  const customers = orderEntries(
    data.breakdowns.byCustomer,
    (row) => row.folded,
    (a, b) => a.name.localeCompare(b.name) || a.customerId.localeCompare(b.customerId),
  );

  return (
    <Section title="By customer">
      {customers.length === 0 ? <Muted>None.</Muted> : (
        <TableCard>
          <TableHeader>
            <TableRow>
              <TableHead>Customer</TableHead>
              <TableHead numeric>{`Net in ${reporting}`}</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {(showAll ? customers : customers.slice(0, firstRows)).map((row) => (
              <TableRow key={row.customerId}>
                <TableCell>
                  <Link to={`/customers/${row.customerId}`} className={recordLinkClass}>
                    {row.name}
                  </Link>
                  <PartsLine parts={entryAmounts(row.folded, places)} />
                </TableCell>
                <TableCell numeric className="align-top">
                  <EntryValue fold={row.folded} value={formatAmount(row.folded.total, places(reporting))} />
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </TableCard>
      )}
      {customers.length > firstRows ? (
        // NP11: the read holds every customer, so the rest is shown in place, with no call.
        <div>
          <Button type="button" variant="outline" size="sm" onClick={() => setShowAll(!showAll)}>
            {showAll ? `Show the first ${firstRows}` : `Show all ${customers.length}`}
          </Button>
        </div>
      ) : null}
    </Section>
  );
}

/** NP12: each account type with its value and its share, the largest first. */
function ByAccountType({ data, places, reporting, shares }: Context) {
  const accountTypes = orderEntries(data.breakdowns.byAccountType, (row) => row.folded, (a, b) => a.type.localeCompare(b.type));

  return (
    <Section title="By account type">
      {accountTypes.length === 0 ? <Muted>None.</Muted> : (
        <TableCard>
          <TableHeader>
            <TableRow>
              <TableHead>Type</TableHead>
              <TableHead numeric>{`Net in ${reporting}`}</TableHead>
              {shares ? <TableHead numeric>Share of net worth</TableHead> : null}
            </TableRow>
          </TableHeader>
          <TableBody>
            {accountTypes.map((row) => (
              <TableRow key={row.type}>
                <TableCell>
                  {row.type}
                  <PartsLine parts={entryAmounts(row.folded, places)} />
                </TableCell>
                {hasFolded(row.folded) ? (
                  <>
                    <TableCell numeric className="align-top">
                      <EntryValue fold={row.folded} value={formatAmount(row.folded.total, places(reporting))} />
                    </TableCell>
                    {shares ? (
                      <TableCell numeric className="align-top">
                        <span className="inline-flex items-center gap-2">
                          <ShareBar fraction={shareFraction(row.folded.total, data.folded.total)} />
                          <span className="min-w-12">{formatShare(row.folded.total, data.folded.total)}</span>
                        </span>
                      </TableCell>
                    ) : null}
                  </>
                ) : (
                  <TableCell numeric colSpan={shares ? 2 : 1} className="align-top">
                    <EntryValue fold={row.folded} value="" />
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </TableCard>
      )}
    </Section>
  );
}

/** NP13–NP15: the holdings in the order sent, each with its value and its share. */
function TopHoldings({ data, places, reporting, shares }: Context) {
  const topHoldings = data.breakdowns.topHoldings;
  // NP15, work first WF13: with one currency, the reporting currency, a value column would repeat Market value.
  const converted = !(data.currencies.length === 1 && data.currencies[0].currency === reporting);

  return (
    <Section title="Top holdings">
      {topHoldings.length === 0 ? <Muted>None.</Muted> : (
        <TableCard label="Top holdings">
          <TableHeader>
            <TableRow>
              <TableHead>Symbol</TableHead>
              <TableHead numeric>Quantity</TableHead>
              <TableHead numeric>Market value</TableHead>
              {converted ? <TableHead numeric>{`In ${reporting}`}</TableHead> : null}
              {shares ? <TableHead numeric>Share</TableHead> : null}
            </TableRow>
          </TableHeader>
          <TableBody>
            {/* NP13: in the order sent; the server ranks the holdings and cuts them to 10. */}
            {topHoldings.map((row) => (
              <TableRow key={row.instrumentId}>
                <TableCell>{row.symbol}</TableCell>
                <TableCell numeric>{formatAmount(row.quantity)}</TableCell>
                <TableCell numeric>{formatMoney(row.marketValue, row.currency, places(row.currency))}</TableCell>
                {row.folded.status === "Folded" && row.folded.value !== null ? (
                  <>
                    {converted ? <TableCell numeric>{formatAmount(row.folded.value, places(reporting))}</TableCell> : null}
                    {shares ? <TableCell numeric>{formatShare(row.folded.value, data.folded.total)}</TableCell> : null}
                  </>
                ) : (
                  // NP14: a holding has one currency, so its row says why it is not converted.
                  <TableCell numeric colSpan={Math.max(1, Number(converted) + Number(shares))} className="text-status-attention-foreground">
                    {`Not converted (${notFoldedReason(row.folded)})`}
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </TableCard>
      )}
    </Section>
  );
}

function TableCard({ label, children }: { label?: string; children: ReactNode }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label={label}>{children}</Table>
      </CardContent>
    </Card>
  );
}
