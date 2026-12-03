import { Link, useParams } from "react-router";
import { DetailGrid, DetailItem, Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAdvisoryFeeRunQuery } from "@/features/advisoryFees/advisoryFeesApi";
import { advisoryRunsForbidden, advisoryRunsNote } from "@/features/advisoryFees/advisoryFeeText";
import { useRunTotals } from "@/features/advisoryFees/AdvisoryFeeRunsPage";
import { FailedCount } from "@/features/interest/InterestRunsPage";
import { triggerLabel } from "@/features/interest/interestText";
import { problemStatus } from "@/features/statementLines/statementLineLabels";
import { formatInstant } from "@/shared/time/instant";

/** FA16: one advisory fee run. */
export function AdvisoryFeeRunPage() {
  const { id } = useParams();
  const { data, error } = useGetAdvisoryFeeRunQuery(id ?? "", { skip: !id });
  const totals = useRunTotals();

  return (
    <Page className="max-w-3xl">
      <PageHeading title="Advisory fee run" />
      {problemStatus(error) === 403 ? <Muted>{advisoryRunsForbidden}</Muted> : null}
      {problemStatus(error) === 404 ? <Muted>Not found</Muted> : null}
      {data ? <Muted>{advisoryRunsNote}</Muted> : null}
      {data ? (
        <Card>
          <CardContent className="flex flex-col gap-4">
            <DetailGrid>
              <DetailItem label="Through">{data.throughDate}</DetailItem>
              <DetailItem label="Billed up to">{data.billingDate}</DetailItem>
              <DetailItem label="Trigger">
                {triggerLabel(data.trigger)}
                {data.trigger === "AccountClosure" && data.accountId ? (
                  <>
                    {" "}
                    <Link to={`/accounts/${data.accountId}`} className={recordLinkClass}>
                      View the account
                    </Link>
                  </>
                ) : null}
              </DetailItem>
              <DetailItem label="Run by">{data.ranBy?.name ?? "The platform"}</DetailItem>
              <DetailItem label="Started">{formatInstant(data.startedAt)}</DetailItem>
              <DetailItem label="Completed">{data.completedAt ? formatInstant(data.completedAt) : "Not finished"}</DetailItem>
              <DetailItem label="Accounts">{data.accountsProcessed}</DetailItem>
              <DetailItem label="Failed">
                <FailedCount count={data.accountsFailed} />
              </DetailItem>
              <DetailItem label="Days accrued">
                {data.daysIncomplete > 0 ? `${data.daysAccrued} (${data.daysIncomplete} incomplete)` : data.daysAccrued}
              </DetailItem>
              <DetailItem label="Charges">{data.chargesCreated}</DetailItem>
              <DetailItem label="Collections">{data.collectionsPosted}</DetailItem>
            </DetailGrid>
            <Table aria-label="Totals per currency">
              <TableHeader>
                <TableRow>
                  <TableHead>Currency</TableHead>
                  <TableHead numeric>Days accrued</TableHead>
                  <TableHead numeric>Accrued</TableHead>
                  <TableHead numeric>Charged</TableHead>
                  <TableHead numeric>Collected</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.totals.map((total) => (
                  <TableRow key={total.currency}>
                    <TableCell>{total.currency}</TableCell>
                    <TableCell numeric>{total.daysAccrued}</TableCell>
                    <TableCell numeric>{totals.money(total.amount, total.currency)}</TableCell>
                    <TableCell numeric>{totals.money(total.chargedAmount, total.currency)}</TableCell>
                    <TableCell numeric>{totals.money(total.collectedAmount, total.currency)}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      ) : null}
    </Page>
  );
}
