import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isNotFound } from "@/features/dueDiligence/problems";
import { useGetReleasedFundUpdatesQuery } from "@/features/fundUpdates/fundUpdatesApi";
import { fundAndSymbol } from "@/features/fundUpdates/fundUpdateText";
import { notAvailable, useReleasedDownload } from "@/features/fundUpdates/releasedFundUpdate";
import { useListParams } from "@/features/managedFunds/useListParams";
import { canReadManagedFunds } from "@/features/session/roles";
import { useGetDealingFundsQuery } from "@/features/unitDealing/unitDealingApi";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/**
 * adviser-portal-fund-update "The released fund updates of a fund" (UP6): the same page for the three roles. The read has no name of the
 * fund; that of the funds which take instructions has one, and leaves out a Closed fund.
 */
export function ReleasedFundUpdatesPage() {
  const { managedFundId = "" } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { page, goTo } = useListParams();
  const funds = useGetDealingFundsQuery();
  const { data, error, refetch } = useGetReleasedFundUpdatesQuery({ fundId: managedFundId, page }, { refetchOnMountOrArgChange: true });
  const { refused, download } = useReleasedDownload(() => void refetch());
  const fund = funds.data?.items.find((item) => item.managedFundId === managedFundId);

  if (isNotFound(error)) {
    return <Muted>Not found</Muted>;
  }
  return (
    <Page>
      <PageHeading title={fund ? `Fund updates of ${fundAndSymbol(fund)}` : "Fund updates"} />
      <Muted>Your firm released these documents. Every adviser and every customer of your firm who is signed in reads the same ones.</Muted>
      <div className="flex flex-wrap gap-x-6 gap-y-1 text-sm">
        <Link to="/fund-updates" className={recordLinkClass}>All funds</Link>
        {canReadManagedFunds(role) ? (
          <Link to={`/managed-funds/${managedFundId}/fund-updates`} className={recordLinkClass}>Quarter ends and figures</Link>
        ) : null}
      </div>
      {refused ? <p className="text-sm">{notAvailable}</p> : null}
      {!data ? (
        <Muted>{error ? "The fund updates could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>No fund update of this fund is released.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Released fund updates">
              <TableHeader>
                <TableRow>
                  <TableHead>Quarter end</TableHead>
                  <TableHead>Released</TableHead>
                  <TableHead />
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map(({ quarterEnd, releasedAt }) => (
                  <TableRow key={quarterEnd}>
                    <TableCell>{quarterEnd}</TableCell>
                    <TableCell>{formatInstant(releasedAt)}</TableCell>
                    <TableCell className="text-right">
                      <Button
                        type="button" variant="outline" size="sm"
                        onClick={() => void download({ managedFundId, symbol: fund?.symbol ?? null }, quarterEnd)}
                      >
                        Download
                      </Button>
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </Page>
  );
}
