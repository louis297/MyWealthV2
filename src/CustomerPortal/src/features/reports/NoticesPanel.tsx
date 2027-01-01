import { useState } from "react";
import { Muted, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { downloadExecution } from "@/features/reports/reportDownload";
import { type ReportCatalogItem, type ReportExecution, useGetExecutionsQuery } from "@/features/reports/reportsApi";
import { formatInstant } from "@/shared/time/instant";

/** The executions of one report that an event made; nothing is asked for a report that the firm was not granted. */
function useNotices(reports: ReportCatalogItem[], code: string) {
  const reportId = reports.find((report) => report.code === code)?.id;
  return useGetExecutionsQuery({ page: 1, reportId, triggerKind: "Event" }, { skip: !reportId }).data;
}

/** customer-portal-fund-tax C175: the notices of a managed fund that the firm made for the Customer. It is the one place for a
 * notice that no entry of an account carries. Nothing is drawn when there is none, or when the reads failed. */
export function NoticesPanel({ reports }: { reports: ReportCatalogItem[] }) {
  const lists = [useNotices(reports, "customer-pricing-error-notice"), useNotices(reports, "customer-fund-exit-notice")];
  const notices = lists
    .flatMap((list) => list?.items ?? [])
    .filter((item) => item.status === "Succeeded")
    .sort((left, right) => Date.parse(right.created) - Date.parse(left.created));
  if (notices.length === 0) {
    return null;
  }

  return (
    <Section title="Notices">
      <Muted>
        Documents that your adviser's firm made for you about a managed fund. A notice that belongs to an entry is also linked on the
        page of its account.
      </Muted>
      <ul className="flex flex-col gap-2">
        {notices.map((notice) => <Notice key={notice.id} notice={notice} />)}
      </ul>
      {lists.some((list) => (list?.totalCount ?? 0) > 20) ? <Muted>The newest 20 of each kind are shown.</Muted> : null}
    </Section>
  );
}

function Notice({ notice }: { notice: ReportExecution }) {
  const [unavailable, setUnavailable] = useState(false);

  return (
    <li className="flex flex-wrap items-center gap-x-3 gap-y-1 text-sm">
      <span>{notice.reportName}</span>
      <span className="text-muted-foreground">{`Made ${formatInstant(notice.created).slice(0, 10)}`}</span>
      <Button
        type="button"
        size="sm"
        variant="outline"
        onClick={() => void downloadExecution(notice.id).then((ok) => setUnavailable(!ok))}
      >
        Download
      </Button>
      {unavailable ? <span className="text-xs text-muted-foreground">Download not available.</span> : null}
    </li>
  );
}
