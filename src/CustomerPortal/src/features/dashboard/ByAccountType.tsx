import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { NetWorth } from "@/features/dashboard/dashboardApi";
import { entryAmounts, isConverted, notCounting } from "@/features/dashboard/fold";
import { formatAmount } from "@/shared/format/money";

/**
 * customer-portal-look C81: one value per account type, ranked by it, the largest first, then by type; the entries
 * with nothing converted last, by type. The amounts of the entry are under the type.
 */
export function ByAccountType({ netWorth }: { netWorth: NetWorth }) {
  const reporting = netWorth.folded.currency;
  const rows = [...netWorth.breakdowns.byAccountType].sort((a, b) => {
    if (isConverted(a.folded) !== isConverted(b.folded)) {
      return isConverted(a.folded) ? -1 : 1;
    }
    if (isConverted(a.folded) && a.folded.total !== b.folded.total) {
      return b.folded.total - a.folded.total;
    }
    return a.type.localeCompare(b.type);
  });

  return (
    <Section title="By account type">
      {rows.length === 0 ? <Muted>No balances.</Muted> : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>Type</TableHead>
                  <TableHead numeric>{`In ${reporting}`}</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {rows.map((row) => {
                  const amounts = entryAmounts(row.folded);
                  const leftOut = notCounting(row.folded);
                  return (
                    <TableRow key={row.type}>
                      <TableCell className="whitespace-normal">
                        <p>{row.type}</p>
                        {amounts ? <p className="text-xs text-muted-foreground">{amounts}</p> : null}
                      </TableCell>
                      <TableCell numeric className="align-top">
                        {isConverted(row.folded) ? (
                          <p>{formatAmount(row.folded.total, reporting)}</p>
                        ) : (
                          <p className="text-status-attention-foreground">Not converted</p>
                        )}
                        {leftOut ? <p className="text-xs text-status-attention-foreground">{leftOut}</p> : null}
                      </TableCell>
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
