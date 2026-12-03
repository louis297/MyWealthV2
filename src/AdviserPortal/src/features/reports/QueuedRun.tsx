import { useEffect, useState } from "react";
import { Link } from "react-router";
import { useAppDispatch } from "@/app/hooks";
import { recordLinkClass, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { downloadExecution } from "@/features/reports/reportDownload";
import { reportExecutionStatusTone } from "@/features/reports/reportLabels";
import type { ReportExecution } from "@/features/reports/reportsApi";
import { api } from "@/shared/api/api";

/** A run that has been queued from a form: the run and the report it is of. */
export type QueuedReport = { id: string; reportId: string };

const pollEvery = 2000;
const pollLimit = 30;

function isDone(status: string) {
  return status === "Succeeded" || status === "Failed";
}

/**
 * adviser-portal-page-structure PS23; adviser-portal-reports "Polling": the run just queued, under the form that queued
 * it. Its status is read every 2 seconds while it is queued or running, at most 30 times, and not after the form is
 * gone. When it ends, the lists of runs are read again.
 */
export function QueuedRun({ executionId, reportName, historyTo }: { executionId: string; reportName: string; historyTo: string }) {
  const dispatch = useAppDispatch();
  const [status, setStatus] = useState("Queued");
  const [downloadError, setDownloadError] = useState(false);

  useEffect(() => {
    let polls = 0;
    let stopped = false;
    let timer = 0;
    const tick = () => {
      polls += 1;
      if (stopped || polls > pollLimit) {
        return;
      }
      void fetch(`/api/reports/executions/${executionId}`, { credentials: "include" }).then(async (response) => {
        if (!response.ok || stopped) {
          return;
        }
        const execution = (await response.json()) as ReportExecution;
        if (stopped) {
          return;
        }
        setStatus(execution.status);
        if (isDone(execution.status)) {
          dispatch(api.util.invalidateTags(["Report"]));
          return;
        }
        timer = window.setTimeout(tick, pollEvery);
      });
    };
    timer = window.setTimeout(tick, pollEvery);
    return () => {
      stopped = true;
      window.clearTimeout(timer);
    };
  }, [dispatch, executionId]);

  async function onDownload() {
    setDownloadError(false);
    setDownloadError(!(await downloadExecution(executionId)));
  }

  return (
    <section aria-label="Run queued" className="flex flex-wrap items-center gap-3 text-sm">
      <span className="font-medium">{reportName}</span>
      <StatusBadge status={status} tone={reportExecutionStatusTone(status)} />
      {status === "Succeeded" ? (
        <Button type="button" variant="outline" size="sm" onClick={() => void onDownload()}>
          Download
        </Button>
      ) : null}
      {downloadError ? <span>Download not available.</span> : null}
      <Link to={historyTo} className={recordLinkClass}>
        History
      </Link>
    </section>
  );
}
