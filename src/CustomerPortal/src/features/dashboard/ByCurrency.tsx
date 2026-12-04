import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { FoldLine, NetWorth } from "@/features/dashboard/dashboardApi";
import { notConvertedReason, onlyReportingCurrency } from "@/features/dashboard/fold";
import { formatAmount } from "@/shared/format/money";

/**
 * customer-portal-look C79: the totals per currency, ranked by their value in the reporting currency, the largest
 * first, then by code; the currencies that are not converted last, by code. The card above holds the total. With the
 * reporting currency only, nothing is converted and there is no "In NZD" column (C82).
 */
export function ByCurrency({ netWorth }: { netWorth: NetWorth }) {
  const reporting = netWorth.folded.currency;
  const lineOf = (currency: string) => netWorth.folded.currencies.find((line) => line.currency === currency);
  const folded = (line: FoldLine | undefined) => line?.status === "Folded" && line.value !== null;
  const rows = [...netWorth.currencies].sort((a, b) => {
    const [lineA, lineB] = [lineOf(a.currency), lineOf(b.currency)];
    if (folded(lineA) !== folded(lineB)) {
      return folded(lineA) ? -1 : 1;
    }
    if (folded(lineA) && lineA!.value !== lineB!.value) {
      return lineB!.value! - lineA!.value!;
    }
    return a.currency.localeCompare(b.currency);
  });
  const liabilities = rows.some((row) => row.liabilities.total !== 0);
  const converted = !onlyReportingCurrency(netWorth);

  return (
    <Section title="By currency">
      {rows.length === 0 ? <Muted>No balances.</Muted> : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Currency</TableHead>
                  <TableHead numeric>Cash</TableHead>
                  <TableHead numeric>Holdings</TableHead>
                  {liabilities ? <TableHead numeric>Liabilities</TableHead> : null}
                  <TableHead numeric>Net</TableHead>
                  {converted ? <TableHead numeric>{`In ${reporting}`}</TableHead> : null}
                </TableRow>
              </TableHeader>
              <TableBody>
                {rows.map((row) => {
                  const line = lineOf(row.currency);
                  return (
                    <TableRow key={row.currency}>
                      <TableCell>{row.currency}</TableCell>
                      <TableCell numeric>{formatAmount(row.assets.cash, row.currency)}</TableCell>
                      <TableCell numeric>{formatAmount(row.assets.holdings, row.currency)}</TableCell>
                      {liabilities ? <TableCell numeric>{formatAmount(row.liabilities.total, row.currency)}</TableCell> : null}
                      <TableCell numeric>{formatAmount(row.net, row.currency)}</TableCell>
                      {converted ? (
                        <TableCell numeric>
                          {folded(line) ? formatAmount(line!.value!, reporting) : (
                            <span className="inline-block text-status-attention-foreground whitespace-normal">
                              {`Not converted (${notConvertedReason(line?.status ?? "NoRate")})`}
                            </span>
                          )}
                        </TableCell>
                      ) : null}
                    </TableRow>
                  );
                })}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
    </Section>
  );
}
