import { useState } from "react";
import { Muted, SelectField, StatusBadge } from "@/components/portal";
import { SelectItem } from "@/components/ui/select";
import { Button } from "@/components/ui/button";
import {
  useGetReportExecutionsQuery,
  useGetReportsQuery,
  type ReportParameters,
  type ReportScope,
} from "@/features/reports/reportsApi";
import { downloadExecution } from "@/features/reports/reportDownload";
import { reportExecutionStatusTone } from "@/features/reports/reportLabels";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

function summary(parameters: ReportParameters): string | null {
  if (typeof parameters.taxYear === "number") {
    return `Tax year ${parameters.taxYear}`;
  }
  if (typeof parameters.date === "string") {
    return `At the end of ${parameters.date}`;
  }
  if (typeof parameters.from === "string" && typeof parameters.to === "string") {
    return `${parameters.from} to ${parameters.to}`;
  }
  return null;
}

export function ReportHistory({ scope }: { scope: ReportScope }) {
  const [page, setPage] = useState(1);
  const [reportId, setReportId] = useState("");
  const [downloadError, setDownloadError] = useState(false);
  const catalog = useGetReportsQuery({ scope });
  const history = useGetReportExecutionsQuery({ scope, page, reportId: reportId || undefined });
  const rows = history.data?.items ?? [];

  function reportName(id: string) {
    return catalog.data?.find((item) => item.id === id)?.name ?? id;
  }

  async function onDownload(id: string) {
    setDownloadError(false);
    setDownloadError(!(await downloadExecution(id)));
  }

  return (
    <section id="report-history" className="flex w-full flex-col gap-2 text-sm">
      <h2 className="text-base font-medium">History</h2>
      <SelectField
        id={`history-report-${scope}`}
        label="History report"
        value={reportId}
        onChange={(event) => {
          setReportId(event.target.value);
          setPage(1);
        }}
      >
        <SelectItem value="">All</SelectItem>
        {catalog.data?.map((item) => (
          <SelectItem key={item.id} value={item.id}>
            {item.name}
          </SelectItem>
        ))}
      </SelectField>
      {history.isLoading ? <Muted>Loading history…</Muted> : null}
      {history.isError ? (
        <div className="flex flex-col items-start gap-2">
          <p>History could not be loaded.</p>
          <Button type="button" variant="outline" size="sm" onClick={() => void history.refetch()}>
            Retry
          </Button>
        </div>
      ) : null}
      {!history.isLoading && !history.isError && rows.length === 0 ? <Muted>No runs yet.</Muted> : null}
      {downloadError ? <p>Download not available.</p> : null}
      {rows.map((item) => {
        const range = summary(item.parameters);
        return (
          <div key={item.id} className="flex flex-wrap items-center gap-2 rounded-md border bg-card px-2 py-1.5">
            <span>{reportName(item.reportId)}</span>
            <StatusBadge status={item.status} tone={reportExecutionStatusTone(item.status)} />
            <span>{item.triggerKind}</span>
            <span>{item.created.slice(0, 10)}</span>
            {range ? <span>{range}</span> : null}
            {item.asOf ? <span>{formatInstant(item.asOf)}</span> : null}
            {item.status === "Succeeded" ? (
              <Button type="button" variant="outline" size="sm" onClick={() => void onDownload(item.id)}>
                Download
              </Button>
            ) : null}
          </div>
        );
      })}
      {history.data ? (
        <Pager page={page} pageSize={20} totalCount={history.data.totalCount} onPage={setPage} />
      ) : null}
    </section>
  );
}
