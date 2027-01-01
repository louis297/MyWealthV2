import { useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import {
  DetailGrid,
  DetailItem,
  FilterBar,
  Messages,
  Muted,
  Page,
  PageHeading,
  recordLinkClass,
  SelectField,
  StatusBadge,
} from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { batchPollEvery } from "@/features/reports/ReportBatchGenerate";
import { reportsWithBatch } from "@/features/reports/reportCatalog";
import { downloadExecution } from "@/features/reports/reportDownload";
import { isBatchActive, reportBatchStatus, reportExecutionStatusTone } from "@/features/reports/reportLabels";
import { problemMessages } from "@/features/reports/reportProblems";
import {
  type ReportBatch,
  useGetReportBatchItemsQuery,
  useGetReportBatchQuery,
  useGetReportBatchesQuery,
  useGetReportsQuery,
  useRetryReportBatchMutation,
} from "@/features/reports/reportsApi";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

const pageSize = 20;

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

/** D123, D124: the period of a batch, "{from} to {to}", or its tax year (adviser-portal-fund-tax-statements TS36). */
function period(batch: ReportBatch): string {
  const { from, to, taxYear } = batch.parameters;
  if (typeof taxYear === "number") {
    return `Tax year ${taxYear}`;
  }
  return typeof from === "string" && typeof to === "string" ? `${from} to ${to}` : "";
}

function BatchStatus({ status }: { status: string }) {
  const badge = reportBatchStatus(status);
  return <StatusBadge status={badge.status} tone={badge.tone} />;
}

/**
 * D123 (report-batches R29): the tab Batches of `/reports`, for a TenantAdmin. The batches of the firm, newest first,
 * with a select Report. A row opens the page of its batch.
 */
export function ReportsBatchesTab() {
  const navigate = useNavigate();
  const [reportId, setReportId] = useState("");
  const [page, setPage] = useState(1);
  const reports = useGetReportsQuery({ scope: "Customer" });
  const batches = useGetReportBatchesQuery({ page, reportId: reportId || undefined });
  const rows = batches.data?.items ?? [];

  return (
    <section className="flex w-full flex-col gap-3 text-sm">
      <FilterBar>
        <SelectField
          id="batches-report"
          label="Report"
          value={reportId}
          onChange={(event) => {
            setReportId(event.target.value);
            setPage(1);
          }}
        >
          <SelectItem value="">All</SelectItem>
          {reportsWithBatch(reports.data).map((item) => (
            <SelectItem key={item.id} value={item.id}>
              {item.name}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {batches.isLoading ? <Muted>Loading batches…</Muted> : null}
      {batches.isError ? (
        <div className="flex flex-col items-start gap-2">
          <p>Batches could not be loaded.</p>
          <Button type="button" variant="outline" size="sm" onClick={() => void batches.refetch()}>
            Retry
          </Button>
        </div>
      ) : null}
      {!batches.isLoading && !batches.isError && rows.length === 0 ? <Muted>No batches yet.</Muted> : null}
      {rows.length > 0 ? (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Batches">
                <TableHeader>
                  <TableRow>
                    <TableHead>Report</TableHead>
                    <TableHead>Period</TableHead>
                    <TableHead>Trigger</TableHead>
                    <TableHead>Created</TableHead>
                    <TableHead>Customers</TableHead>
                    <TableHead>Made</TableHead>
                    <TableHead>Failed</TableHead>
                    <TableHead>Status</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {rows.map((item) => (
                    <TableRow
                      key={item.id}
                      className="cursor-pointer"
                      onClick={() => void navigate(`/reports/batches/${item.id}`)}
                    >
                      <TableCell>
                        <Link to={`/reports/batches/${item.id}`} className={recordLinkClass}>
                          {item.reportName}
                        </Link>
                      </TableCell>
                      <TableCell>{period(item)}</TableCell>
                      <TableCell>{item.triggerKind}</TableCell>
                      <TableCell>{item.created.slice(0, 10)}</TableCell>
                      <TableCell className="tabular-nums">{item.customers}</TableCell>
                      <TableCell className="tabular-nums">{item.succeeded}</TableCell>
                      <TableCell className="tabular-nums">{item.failed}</TableCell>
                      <TableCell>
                        <BatchStatus status={item.status} />
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          {(batches.data?.totalCount ?? 0) > pageSize ? (
            <Pager page={page} pageSize={pageSize} totalCount={batches.data?.totalCount ?? 0} onPage={setPage} />
          ) : null}
        </>
      ) : null}
    </section>
  );
}

/** D124: the choices of the select Status of the items, and the execution status each sends. */
const itemStatuses = [
  { value: "", label: "All" },
  { value: "Failed", label: "Failed" },
  { value: "Queued", label: "Waiting" },
  { value: "Running", label: "Running" },
  { value: "Succeeded", label: "Made" },
];

/**
 * D124 (report-batches R30): the page of a report batch. Its header, a retry when it ended with failures or could not
 * start, and its items. It is read again every 5 seconds while it waits or runs, and not after the page is left.
 */
export function ReportBatchPage() {
  const { id = "" } = useParams();
  const [active, setActive] = useState(true);
  const polling = { pollingInterval: active ? batchPollEvery : 0 };
  const batch = useGetReportBatchQuery(id, polling);
  const stillActive = batch.data ? isBatchActive(batch.data.status) : true;
  if (stillActive !== active) {
    setActive(stillActive);
  }

  if (isNotFound(batch.error)) {
    return (
      <Page>
        <Muted>Not found</Muted>
      </Page>
    );
  }

  if (!batch.data) {
    return (
      <Page>
        <Muted>{batch.isError ? "The batch could not be loaded." : "Loading…"}</Muted>
      </Page>
    );
  }

  return (
    <Page>
      <BatchHeader batch={batch.data} />
      <BatchItems batchId={id} polling={polling} />
    </Page>
  );
}

function BatchHeader({ batch }: { batch: ReportBatch }) {
  const [retry, { isLoading }] = useRetryReportBatchMutation();
  const [messages, setMessages] = useState<string[]>([]);
  const action =
    batch.status === "CompletedWithFailures" ? `Retry failed (${batch.failed})` : batch.status === "Failed" ? "Start again" : null;

  async function onRetry() {
    setMessages([]);
    try {
      await retry(batch.id).unwrap();
    } catch (error: unknown) {
      const problems = problemMessages(error);
      setMessages(problems.length > 0 ? problems : ["The batch could not be retried."]);
    }
  }

  const counts: [string, number][] = [
    ["Customers", batch.customers],
    ["Waiting", batch.queued],
    ["Running", batch.running],
    ["Made", batch.succeeded],
    ["Failed", batch.failed],
  ];

  return (
    <>
      <PageHeading
        title={batch.reportName}
        description={period(batch)}
        actions={
          action ? (
            <Button type="button" size="sm" disabled={isLoading} onClick={() => void onRetry()}>
              {action}
            </Button>
          ) : null
        }
      />
      <Messages messages={messages} />
      <DetailGrid>
        <DetailItem label="Trigger">{batch.triggerKind}</DetailItem>
        <DetailItem label="Asked for by">{batch.triggeredBy ? batch.triggeredBy.name : "By a schedule"}</DetailItem>
        <DetailItem label="Created">{formatInstant(batch.created)}</DetailItem>
        <DetailItem label="Status">
          <BatchStatus status={batch.status} />
        </DetailItem>
      </DetailGrid>
      <ul aria-label="Counts" className="flex flex-wrap gap-6 text-sm">
        {counts.map(([label, value]) => (
          <li key={label} className="flex flex-col">
            <span className="text-xs text-muted-foreground">{label}</span>
            <span className="font-medium tabular-nums">{value}</span>
          </li>
        ))}
      </ul>
    </>
  );
}

function BatchItems({ batchId, polling }: { batchId: string; polling: { pollingInterval: number } }) {
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const [downloadError, setDownloadError] = useState(false);
  const items = useGetReportBatchItemsQuery({ id: batchId, page, status: status || undefined }, polling);
  const rows = items.data?.items ?? [];

  async function onDownload(executionId: string) {
    setDownloadError(false);
    setDownloadError(!(await downloadExecution(executionId)));
  }

  return (
    <section className="flex w-full flex-col gap-3 text-sm">
      <h2 className="text-base font-medium">Customers</h2>
      <FilterBar>
        <SelectField
          id="batch-items-status"
          label="Status"
          value={status}
          onChange={(event) => {
            setStatus(event.target.value);
            setPage(1);
          }}
        >
          {itemStatuses.map((item) => (
            <SelectItem key={item.label} value={item.value}>
              {item.label}
            </SelectItem>
          ))}
        </SelectField>
      </FilterBar>
      {items.isLoading ? <Muted>Loading customers…</Muted> : null}
      {!items.isLoading && !items.isError && rows.length === 0 ? <Muted>No customers.</Muted> : null}
      {downloadError ? <p>Download not available.</p> : null}
      {rows.length > 0 ? (
        <>
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Items">
                <TableHeader>
                  <TableRow>
                    <TableHead>Customer</TableHead>
                    <TableHead>Status</TableHead>
                    <TableHead>Reason</TableHead>
                    <TableHead />
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {rows.map((item) => (
                    <TableRow key={item.executionId}>
                      <TableCell>
                        <Link to={`/customers/${item.customerId}/reports`} className={recordLinkClass}>
                          {item.customerName}
                        </Link>
                      </TableCell>
                      <TableCell>
                        <StatusBadge status={item.status} tone={reportExecutionStatusTone(item.status)} />
                      </TableCell>
                      <TableCell className="whitespace-normal">
                        {item.status === "Failed" ? (item.failureReason ?? "The report could not be made.") : ""}
                      </TableCell>
                      <TableCell className="text-right">
                        {item.status === "Succeeded" ? (
                          <Button type="button" variant="outline" size="sm" onClick={() => void onDownload(item.executionId)}>
                            Download
                          </Button>
                        ) : null}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
          {(items.data?.totalCount ?? 0) > pageSize ? (
            <Pager page={page} pageSize={pageSize} totalCount={items.data?.totalCount ?? 0} onPage={setPage} />
          ) : null}
        </>
      ) : null}
    </section>
  );
}
