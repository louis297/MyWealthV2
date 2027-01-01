import { Link, useSearchParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { CheckField, Muted, Page, PageHeading, recordLinkClass, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { fundAndSymbol, noneReleased } from "@/features/fundUpdates/fundUpdateText";
import { notAvailable, useReleasedDownload } from "@/features/fundUpdates/releasedFundUpdate";
import { fundStatusTone } from "@/features/managedFunds/fundText";
import { type ManagedFund, useGetManagedFundsQuery } from "@/features/managedFunds/managedFundsApi";
import { canReadManagedFunds } from "@/features/session/roles";
import { useGetDealingFundsQuery } from "@/features/unitDealing/unitDealingApi";
import { Pager } from "@/shared/components/Pager";

function FundRow({ fund }: { fund: ManagedFund }) {
  return (
    <TableRow>
      <TableCell className="min-w-40 whitespace-normal">
        <Link to={`/managed-funds/${fund.id}/fund-updates`} className={recordLinkClass}>{fund.name}</Link>
      </TableCell>
      <TableCell>{fund.unit?.symbol ?? "No unit"}</TableCell>
      <TableCell>
        <StatusBadge status={fund.status} tone={fundStatusTone(fund.status)} />
      </TableCell>
      <TableCell>{fund.latestFundUpdate ?? noneReleased}</TableCell>
      <TableCell>{fund.targetInvestmentMix === null ? "Not stated" : "Stated"}</TableCell>
      <TableCell>{fund.unit ? (fund.unit.dealtThrough ?? "Not dealt yet") : null}</TableCell>
    </TableRow>
  );
}

/** UP4: every fund of the firm, for a person who may read the funds. */
function FundsOfTheFirm() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  const withClosed = params.get("closed") === "1";
  const { data, isError } = useGetManagedFundsQuery({ enabledOnly: !withClosed, page, pageSize: 20 });

  function goTo(next: number, closed: boolean) {
    setParams({ ...(closed ? { closed: "1" } : {}), page: String(next) });
  }

  return (
    <>
      <CheckField checked={withClosed} onChange={(event) => goTo(1, event.target.checked)}>
        Show closed funds
      </CheckField>
      {!data ? (
        <Muted>{isError ? "The funds could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>Your firm has no managed fund.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Funds">
              <TableHeader>
                <TableRow>
                  <TableHead>Fund</TableHead>
                  <TableHead>Unit</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead className="py-1.5 whitespace-normal">Latest released fund update</TableHead>
                  <TableHead>Target mix</TableHead>
                  <TableHead>Dealt through</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((fund) => <FundRow key={fund.id} fund={fund} />)}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={(next) => goTo(next, withClosed)} />
    </>
  );
}

/** UP5: what an Adviser reads, who opens no route under `/managed-funds`. */
function ReleasedByTheFirm() {
  const { data, isError, refetch } = useGetDealingFundsQuery(undefined, { refetchOnMountOrArgChange: true });
  const { refused, download } = useReleasedDownload(() => void refetch());
  return (
    <>
      <Muted>The fund updates that your firm released for its managed funds. A fund update is about a fund, not about a customer.</Muted>
      {refused ? <p className="text-sm">{notAvailable}</p> : null}
      {!data ? (
        <Muted>{isError ? "The funds could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>Your firm has no managed fund that takes instructions.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Funds">
              <TableHeader>
                <TableRow>
                  <TableHead>Fund</TableHead>
                  <TableHead>Latest fund update</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((fund) => (
                  <TableRow key={fund.managedFundId}>
                    <TableCell className="min-w-40 whitespace-normal">
                      <Link to={`/fund-updates/${fund.managedFundId}`} className={recordLinkClass}>{fundAndSymbol(fund)}</Link>
                    </TableCell>
                    <TableCell>
                      {fund.latestFundUpdate === null ? noneReleased : (
                        <div className="flex items-center gap-3">
                          <span>{fund.latestFundUpdate}</span>
                          <Button type="button" variant="outline" size="sm" onClick={() => void download(fund, fund.latestFundUpdate!)}>
                            Download
                          </Button>
                        </div>
                      )}
                    </TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
    </>
  );
}

/** adviser-portal-fund-update "The page Fund updates" (UP4, UP5): the funds of the firm and their fund updates, by who reads. */
export function FundUpdatesLandingPage() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return (
    <Page>
      <PageHeading title="Fund updates" />
      <Muted>Every date on this page is a UTC date.</Muted>
      {canReadManagedFunds(role) ? <FundsOfTheFirm /> : <ReleasedByTheFirm />}
    </Page>
  );
}
