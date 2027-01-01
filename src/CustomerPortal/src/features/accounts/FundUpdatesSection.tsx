import { Muted, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type DealingFund, useGetReleasedFundUpdatesQuery } from "@/features/accounts/accountsApi";
import { DownloadLink } from "@/features/accounts/DownloadLink";
import { downloadFundUpdate } from "@/features/reports/reportDownload";
import { formatInstant } from "@/shared/time/instant";

const title = "Fund updates";

/** customer-portal-fund-tax C156, C157: the released fund updates of the funds an account holds units of, in the order of its
 * holdings. Nothing is drawn when there are none, or when the reads failed. */
export function FundUpdatesSection({ funds }: { funds: DealingFund[] }) {
  const released = funds.filter((fund) => fund.latestFundUpdate !== null);
  const { data } = useGetReleasedFundUpdatesQuery(released.map((fund) => fund.managedFundId), { skip: released.length === 0 });
  const rows = released.flatMap((fund) => (data?.[fund.managedFundId]?.items ?? []).map((update) => ({ fund, ...update })));
  if (rows.length === 0) {
    return null;
  }

  return (
    <Section title={title}>
      <Muted>
        Your adviser's firm releases a fund update for a quarter of a fund. It is a document about the fund, not about this account.
      </Muted>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label={title}>
            <TableHeader>
              <TableRow>
                <TableHead>Fund</TableHead>
                <TableHead>Quarter to</TableHead>
                <TableHead>Released</TableHead>
                <TableHead />
              </TableRow>
            </TableHeader>
            <TableBody>
              {rows.map(({ fund, quarterEnd, releasedAt }) => (
                <TableRow key={`${fund.managedFundId} ${quarterEnd}`}>
                  <TableCell className="min-w-36 whitespace-normal">{`${fund.name} (${fund.symbol})`}</TableCell>
                  <TableCell>{quarterEnd}</TableCell>
                  <TableCell>{formatInstant(releasedAt).slice(0, 10)}</TableCell>
                  <TableCell>
                    <DownloadLink name="Download" download={() => downloadFundUpdate(fund, quarterEnd)} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      {released.some((fund) => (data?.[fund.managedFundId]?.totalCount ?? 0) > 8) ? <Muted>The latest 8 are shown.</Muted> : null}
    </Section>
  );
}
