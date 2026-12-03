import { type ReactNode, useState } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { ByCurrencyTable } from "@/features/dashboard/ByCurrencyTable";
import { EntryValue, entryAmounts, hasFolded, orderEntries, PartsLine, type Places } from "@/features/dashboard/foldedEntry";
import { ShareBar } from "@/shared/components/ShareBar";
import { formatShare, shareFraction } from "@/shared/format/share";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import type { NetWorth } from "@/features/dashboard/dashboardApi";
import { notFoldedReason } from "@/features/dashboard/valuationText";
import { formatAmount, formatMoney } from "@/shared/format/money";

/**
 * The tables of the Dashboard under its first row (adviser-portal-dashboard-work-first "Layout", rows 2 to 6). Every
 * amount is written with the decimal places of its currency (WF14).
 */
/** NP11: By customer opens with this many rows. */
const firstRows = 10;

export function NetWorthView({ data }: { data: NetWorth }) {
  const [showAll, setShowAll] = useState(false);
  const catalogue = useGetCurrenciesQuery();
  const places: Places = (code) => catalogue.data?.find((currency) => currency.code === code)?.decimalPlaces;
  const currencies = data.currencies;
  const byCustomer = data.breakdowns.byCustomer;
  const byAccountType = data.breakdowns.byAccountType;
  const topHoldings = data.breakdowns.topHoldings;
  const byCustodyMode = data.breakdowns.byCustodyMode;
  const reporting = data.folded.currency;
  // NP15, work first WF13: with one currency, the reporting currency, a value column would repeat Market value.
  const converted = !(currencies.length === 1 && currencies[0].currency === reporting);
  // NP12: no share of a total of 0 or below.
  const shares = data.folded.total > 0;
  const accountTypes = orderEntries(byAccountType, (row) => row.folded, (a, b) => a.type.localeCompare(b.type));
  // NP10: the largest value first, then by name and id; the server sends the customers by name.
  const customers = orderEntries(
    byCustomer,
    (row) => row.folded,
    (a, b) => a.name.localeCompare(b.name) || a.customerId.localeCompare(b.customerId),
  );

  return (
    <div className="flex flex-col gap-6">
      <Section title="By currency">
        {currencies.length === 0 ? <Muted>No balances.</Muted> : <ByCurrencyTable data={data} />}
      </Section>
      <div className="grid gap-6 md:grid-cols-2">
        <CustodyFigure
          title="Funds under management"
          entry={byCustodyMode.find((row) => row.custodyMode === "Custodial")}
          places={places}
        />
        <CustodyFigure
          title="External assets"
          entry={byCustodyMode.find((row) => row.custodyMode === "External")}
          places={places}
        />
      </div>
      <Section title="By customer">
        {byCustomer.length === 0 ? <Muted>None.</Muted> : (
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
      <Section title="By account type">
        {byAccountType.length === 0 ? <Muted>None.</Muted> : (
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
                    <TableCell numeric colSpan={shares ? 2 : 1} className="text-status-attention-foreground">
                      {`Not converted (${notFoldedReason(row.folded)})`}
                    </TableCell>
                  )}
                </TableRow>
              ))}
            </TableBody>
          </TableCard>
        )}
      </Section>
    </div>
  );
}

/** One custody mode's assets per currency (custody-mode-grouping D24, D25). */
function CustodyFigure({
  title,
  entry,
  places,
}: {
  title: string;
  entry?: NetWorth["breakdowns"]["byCustodyMode"][number];
  places: Places;
}) {
  return (
    <Section title={title}>
      {!entry || entry.currencies.length === 0 ? <Muted>None.</Muted> : (
        <TableCard>
          <TableHeader>
            <TableRow>
              <TableHead>Currency</TableHead>
              <TableHead numeric>Assets</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {entry.currencies.map((row) => (
              <TableRow key={row.currency}>
                <TableCell>{row.currency}</TableCell>
                <TableCell numeric>{formatAmount(row.assets.total, places(row.currency))}</TableCell>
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
