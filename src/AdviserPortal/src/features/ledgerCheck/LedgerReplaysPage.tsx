import { Link, useSearchParams } from "react-router";
import { Muted, Page, PageHeading, recordLinkClass } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { ledgerReplaysPageSize, useGetLedgerReplaysQuery, type LedgerReplay } from "@/features/ledgerCheck/ledgerApi";
import {
  byText,
  causeLabel,
  guidOrUndefined,
  money,
  noRecord,
  noRecordForFilter,
  quantity,
  recordsForbidden,
  recordsNotFound,
  recordsNote,
} from "@/features/ledgerCheck/ledgerText";
import { problemStatus } from "@/features/statementLines/statementLineLabels";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** LC13: the label of the cause, linked to the Transaction that caused the record. */
function CauseCell({ record }: { record: LedgerReplay }) {
  return record.causeTransactionId ? (
    <Link to={`/transactions/${record.causeTransactionId}`} className={recordLinkClass}>
      {causeLabel(record.cause)}
    </Link>
  ) : (
    <>{causeLabel(record.cause)}</>
  );
}

function pageOf(value: string | null) {
  const page = Number(value);
  return Number.isInteger(page) && page >= 1 ? page : 1;
}

/** "Records of E2" or "Records of BBB in E2", from the first row. */
function filterTitle(first: LedgerReplay | undefined, instrumentId: string | undefined) {
  if (!first) {
    return "Records of this filter";
  }
  return instrumentId ? `Records of ${first.instrument.symbol} in ${first.account.name}` : `Records of ${first.account.name}`;
}

/** adviser-portal-ledger-check LC13, LC14: the ledger replay records of the firm. TenantAdmin. */
export function LedgerReplaysPage() {
  const [params, setParams] = useSearchParams();
  const accountId = guidOrUndefined(params.get("accountId"));
  const instrumentId = guidOrUndefined(params.get("instrumentId"));
  const page = pageOf(params.get("page"));
  const filtered = accountId !== undefined || instrumentId !== undefined;
  const { data, error } = useGetLedgerReplaysQuery({ page, accountId, instrumentId });
  const status = problemStatus(error);

  const onPage = (next: number) => {
    const updated = new URLSearchParams();
    if (accountId) {
      updated.set("accountId", accountId);
    }
    if (instrumentId) {
      updated.set("instrumentId", instrumentId);
    }
    updated.set("page", String(next));
    setParams(updated);
  };

  return (
    <Page>
      <PageHeading title="Ledger replay records" />
      <Muted>{recordsNote}</Muted>
      <div className="flex flex-wrap items-baseline gap-3 text-sm">
        <Link to="/ledger-check" className={recordLinkClass}>
          Ledger check
        </Link>
        {filtered ? (
          <>
            <p>{filterTitle(data?.items[0], instrumentId)}</p>
            <Link to="/ledger-replays" className={recordLinkClass}>
              All records
            </Link>
          </>
        ) : null}
      </div>
      {status === 403 ? (
        <Muted>{recordsForbidden}</Muted>
      ) : status === 404 ? (
        <Muted>{recordsNotFound}</Muted>
      ) : data && data.totalCount === 0 ? (
        <Muted>{filtered ? noRecordForFilter : noRecord}</Muted>
      ) : data ? (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Ledger replay records">
                <TableHeader>
                  <TableRow>
                    <TableHead>Replayed</TableHead>
                    <TableHead>Cause</TableHead>
                    <TableHead>By</TableHead>
                    <TableHead>Account</TableHead>
                    <TableHead>Instrument</TableHead>
                    <TableHead numeric>Quantity</TableHead>
                    <TableHead numeric>Cost before</TableHead>
                    <TableHead numeric>Cost after</TableHead>
                    <TableHead numeric>Restated legs</TableHead>
                    <TableHead />
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.items.map((record) => (
                    <TableRow key={record.id}>
                      <TableCell>{formatInstant(record.replayedAt)}</TableCell>
                      <TableCell>
                        <CauseCell record={record} />
                      </TableCell>
                      <TableCell>{byText(record)}</TableCell>
                      <TableCell>
                        <Link to={`/accounts/${record.account.id}`} className={recordLinkClass}>
                          {record.account.name}
                        </Link>
                        <span className="block text-xs text-muted-foreground">{record.account.custodyMode}</span>
                      </TableCell>
                      <TableCell>{record.instrument.symbol}</TableCell>
                      <TableCell numeric>{quantity(record.quantity)}</TableCell>
                      <TableCell numeric>{money(record.costBefore, record.costCurrency)}</TableCell>
                      <TableCell numeric>{money(record.costAfter, record.costCurrency)}</TableCell>
                      <TableCell numeric>{record.restatedLegs}</TableCell>
                      <TableCell>
                        <Link to={`/ledger-replays/${record.id}`} className={recordLinkClass}>
                          Open
                        </Link>
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          {data.totalCount > ledgerReplaysPageSize ? (
            <Pager page={page} pageSize={ledgerReplaysPageSize} totalCount={data.totalCount} onPage={onPage} />
          ) : null}
        </>
      ) : null}
    </Page>
  );
}
