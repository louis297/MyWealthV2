import { useState } from "react";
import { Link, useLocation, useParams } from "react-router";
import { ConflictNotice, DetailGrid, DetailItem, Messages, Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { problemCode, staleRowVersion } from "@/shared/api/problem";
import {
  portfolioStatusTone,
  useDisablePortfolioMutation,
  useGetAssignedAccountsQuery,
  useGetPortfolioQuery,
  useRebalancePortfolioMutation,
} from "@/features/portfolios/portfoliosApi";
import { assetCategoryText } from "@/features/portfolios/assetCategories";
import { AssetMixSection, PurposeSection } from "@/features/portfolios/PortfolioPurposeSections";
import { AssignmentRebalanceLine } from "@/features/rebalances/AssignmentRebalanceLine";
import { useConfirmRebalanceMutation, useLazyGetRebalancesQuery } from "@/features/rebalances/rebalancesApi";
import { cn } from "cn";

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

/** P12: only a stale rowVersion shows the conflict notice; any other 409 code shows the server detail. */
function isStaleRowVersion(error: unknown) {
  return problemCode(error) === staleRowVersion;
}

function problemMessages(error: unknown): string[] {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return [];
  }
  const data = (error as { data?: { errors?: Record<string, string[]>; detail?: string } }).data;
  if (data?.errors) {
    return Object.values(data.errors).flat();
  }
  if (data?.detail) {
    return [data.detail];
  }
  return [];
}

/**
 * adviser-portal-page-structure PS31; adviser-portal-portfolios P3: the page of a portfolio, which is read: the base
 * currency and the status, what it is for and its asset mix (P21, P22), the target lines and the assigned accounts with their two actions. Edit opens the form.
 */
export function PortfolioDetailPage() {
  const { id } = useParams();
  const portfolio = useGetPortfolioQuery(id ?? "", { skip: !id });
  const assigned = useGetAssignedAccountsQuery(id ?? "", { skip: !id });
  const [disablePortfolio] = useDisablePortfolioMutation();
  const [rebalancePortfolio] = useRebalancePortfolioMutation();
  const [messages, setMessages] = useState<string[]>([]);
  const [conflict, setConflict] = useState(false);
  // PS31: the edit form says, when it returns here, that its save queued proposals.
  const location = useLocation();
  const [queued, setQueued] = useState(Boolean((location.state as { queued?: boolean } | null)?.queued));
  const [confirmed, setConfirmed] = useState<string[]>([]);
  const [listProposals] = useLazyGetRebalancesQuery();
  const [confirmRebalance] = useConfirmRebalanceMutation();

  async function onRebalance() {
    if (!id) {
      return;
    }
    try {
      const result = await rebalancePortfolio(id).unwrap();
      setQueued(Boolean(result?.jobId));
      setMessages([]);
    } catch (error: unknown) {
      setQueued(false);
      setMessages(problemMessages(error));
    }
  }

  /** P20: confirms each Proposed rebalance of the portfolio in turn, then says how many were confirmed and why the
   * others were refused. There is no bulk route (rebalances §11 point 4). */
  async function onConfirmProposals() {
    if (!id) {
      return;
    }
    const proposals = (await listProposals({ portfolioId: id, status: "Proposed", pageSize: 100 }).unwrap()).items;
    if (proposals.length === 0) {
      setConfirmed(["No proposals wait for confirmation."]);
      return;
    }
    if (!window.confirm(`Confirm ${proposals.length} proposals?`)) {
      return;
    }
    let count = 0;
    const refusals: string[] = [];
    for (const proposal of proposals) {
      try {
        await confirmRebalance({ id: proposal.id, rowVersion: proposal.rowVersion }).unwrap();
        count++;
      } catch (error: unknown) {
        const reasons = problemMessages(error);
        refusals.push(reasons.length > 0 ? reasons.join(" ") : "This rebalance has changed.");
      }
    }
    setConfirmed([`${count} of ${proposals.length} proposals confirmed.`, ...refusals]);
  }

  async function onDisable() {
    const current = portfolio.data;
    if (!current?.isActive) {
      return;
    }
    try {
      await disablePortfolio({ id: current.id, rowVersion: current.rowVersion }).unwrap();
      setConflict(false);
      setMessages([]);
    } catch (error: unknown) {
      if (isStaleRowVersion(error)) {
        setConflict(true);
        setMessages([]);
        void portfolio.refetch();
        return;
      }
      setConflict(false);
      setMessages(problemMessages(error));
    }
  }

  if (isNotFound(portfolio.error)) {
    return <Muted>Not found</Muted>;
  }

  if (portfolio.isLoading || assigned.isLoading || !portfolio.data || !assigned.data) {
    return <Muted>Loading…</Muted>;
  }

  const data = portfolio.data;

  return (
    <Page>
      <PageHeading
        title={data.name}
        actions={
          <>
            <Link to={`/portfolios/${data.id}/edit`} className={cn(buttonVariants({ variant: "outline" }))}>
              Edit
            </Link>
            {data.isActive ? (
              <Button type="button" variant="destructive" onClick={() => void onDisable()}>
                Disable
              </Button>
            ) : null}
          </>
        }
      />
      {queued ? <p>Proposals queued.</p> : null}
      <Messages messages={confirmed} />
      {conflict ? <ConflictNotice /> : null}
      <Messages messages={messages} />
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Base currency">{data.baseCurrency}</DetailItem>
            <DetailItem label="Status">
              <StatusBadge status={data.isActive ? "Active" : "Inactive"} tone={portfolioStatusTone(data.isActive)} />
            </DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
      <PurposeSection portfolio={data} />
      <AssetMixSection mix={data.assetMix} />
      <Section title="Target lines">
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Target lines">
              <TableHeader>
                <TableRow>
                  <TableHead>Instrument</TableHead>
                  <TableHead numeric>Weight</TableHead>
                  <TableHead>Asset category</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.lines.map((line) => (
                  <TableRow key={line.instrumentId}>
                    <TableCell>{line.symbol}</TableCell>
                    <TableCell numeric>{String(line.targetWeight)}</TableCell>
                    <TableCell>{assetCategoryText(line.assetCategories)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      </Section>
      <Section
        title="Assigned accounts"
        actions={
          <div className="flex flex-wrap gap-2">
            <Button type="button" variant="outline" onClick={() => void onRebalance()}>
              Rebalance accounts
            </Button>
            <Button type="button" variant="outline" onClick={() => void onConfirmProposals()}>
              Confirm proposals
            </Button>
          </div>
        }
      >
        {assigned.data.length === 0 ? <Muted>No accounts are assigned to this portfolio.</Muted> : (
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Account</TableHead>
                    <TableHead>Rebalance</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {assigned.data.map((row) => (
                    <TableRow key={row.account.id}>
                      <TableCell>
                        <Link to={`/accounts/${row.account.id}`} className={recordLinkClass}>
                          {row.account.name}
                        </Link>
                      </TableCell>
                      <TableCell>
                        <AssignmentRebalanceLine rebalance={row.assignment.rebalance} as="span" />
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
        )}
      </Section>
    </Page>
  );
}
