import { Link, useParams } from "react-router";
import { DetailGrid, DetailItem, Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetLedgerReplayQuery } from "@/features/ledgerCheck/ledgerApi";
import {
  byText,
  causeLabel,
  figure,
  money,
  noLegRestated,
  noRow,
  quantity,
  recordNotFound,
  recordsForbidden,
  typeLabel,
} from "@/features/ledgerCheck/ledgerText";
import { problemStatus } from "@/features/statementLines/statementLineLabels";
import { formatInstant } from "@/shared/time/instant";

/** adviser-portal-ledger-check LC15: one ledger replay record with its restated legs. TenantAdmin. */
export function LedgerReplayPage() {
  const { id } = useParams();
  const { data, error } = useGetLedgerReplayQuery(id ?? "", { skip: !id });
  const status = problemStatus(error);

  return (
    <Page>
      <PageHeading title="Ledger replay record" />
      {status === 404 ? <Muted>{recordNotFound}</Muted> : null}
      {status === 403 ? <Muted>{recordsForbidden}</Muted> : null}
      {data ? (
        <>
          <Card>
            <CardContent>
              <DetailGrid>
                <DetailItem label="Replayed">{formatInstant(data.replayedAt)}</DetailItem>
                <DetailItem label="Cause">
                  <span>{causeLabel(data.cause)}</span>
                  {data.causeTransactionId ? (
                    <Link to={`/transactions/${data.causeTransactionId}`} className={`${recordLinkClass} block`}>
                      Open the transaction
                    </Link>
                  ) : null}
                </DetailItem>
                <DetailItem label="By">{byText(data)}</DetailItem>
                <DetailItem label="Account">
                  <Link to={`/accounts/${data.account.id}`} className={recordLinkClass}>
                    {data.account.name}
                  </Link>
                </DetailItem>
                <DetailItem label="Instrument">{`${data.instrument.symbol} ${data.instrument.name}`}</DetailItem>
                <DetailItem label="Quantity">{quantity(data.quantity)}</DetailItem>
                <DetailItem label="Cost">
                  {`${money(data.costBefore, data.costCurrency)} before, ${money(data.costAfter, data.costCurrency)} after`}
                </DetailItem>
                <DetailItem label="Holdings row before">
                  {data.projectionBefore ? figure(data.projectionBefore, data.costCurrency) : noRow}
                </DetailItem>
                <DetailItem label="Restated legs">{data.restatedLegs}</DetailItem>
              </DetailGrid>
            </CardContent>
          </Card>
          {data.legs.length === 0 ? (
            <Muted>{noLegRestated}</Muted>
          ) : (
            <Card className="gap-0 py-0">
              <CardContent className="px-0">
                <Table aria-label="Restated legs">
                  <TableHeader>
                    <TableRow>
                      <TableHead>Booked</TableHead>
                      <TableHead>Type</TableHead>
                      <TableHead>Transaction</TableHead>
                      <TableHead numeric>Quantity</TableHead>
                      <TableHead numeric>Cost before</TableHead>
                      <TableHead numeric>Cost after</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {data.legs.map((leg) => (
                      <TableRow key={leg.transactionId}>
                        <TableCell>{formatInstant(leg.bookedAt)}</TableCell>
                        <TableCell>{typeLabel(leg.type)}</TableCell>
                        <TableCell>
                          <Link to={`/transactions/${leg.transactionId}`} className={recordLinkClass}>
                            Open
                          </Link>
                        </TableCell>
                        <TableCell numeric>{quantity(leg.quantity)}</TableCell>
                        <TableCell numeric>{money(leg.costBefore, data.costCurrency)}</TableCell>
                        <TableCell numeric>{money(leg.costAfter, data.costCurrency)}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </CardContent>
            </Card>
          )}
          <div className="flex flex-wrap gap-3 text-sm">
            <Link
              to={`/ledger-replays?accountId=${data.account.id}&instrumentId=${data.instrument.id}`}
              className={recordLinkClass}
            >
              All records of this holding
            </Link>
            <Link to="/ledger-replays" className={recordLinkClass}>
              Ledger replay records
            </Link>
          </div>
        </>
      ) : null}
    </Page>
  );
}
