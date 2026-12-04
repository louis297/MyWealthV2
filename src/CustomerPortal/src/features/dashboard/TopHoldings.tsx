import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { NetWorth } from "@/features/dashboard/dashboardApi";
import { notConvertedReason, onlyReportingCurrency } from "@/features/dashboard/fold";
import { formatAmount, formatMoney } from "@/shared/format/money";

/**
 * customer-portal-look C80: the top holdings in the order sent, at most 10 (C4), so the order of the list is the order
 * of its last column. The page does not sort and does not cut.
 */
export function TopHoldings({ netWorth }: { netWorth: NetWorth }) {
  const reporting = netWorth.folded.currency;
  const holdings = netWorth.breakdowns.topHoldings;
  // C82: with the reporting currency only, the column would repeat Market value.
  const converted = !onlyReportingCurrency(netWorth);

  return (
    <Section title="Top holdings">
      {holdings.length === 0 ? <Muted>No balances.</Muted> : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Holding</TableHead>
                  <TableHead numeric>Market value</TableHead>
                  {converted ? <TableHead numeric>{`In ${reporting}`}</TableHead> : null}
                </TableRow>
              </TableHeader>
              <TableBody>
                {holdings.map((holding) => (
                  <TableRow key={holding.instrumentId}>
                    <TableCell>{holding.symbol}</TableCell>
                    <TableCell numeric>{formatMoney(holding.marketValue, holding.currency)}</TableCell>
                    {converted ? (
                      <TableCell numeric>
                        {holding.folded.status === "Folded" && holding.folded.value !== null ? (
                          formatAmount(holding.folded.value, reporting)
                        ) : (
                          <span className="inline-block text-status-attention-foreground whitespace-normal">
                            {`Not converted (${notConvertedReason(holding.folded.status)})`}
                          </span>
                        )}
                      </TableCell>
                    ) : null}
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
    </Section>
  );
}
