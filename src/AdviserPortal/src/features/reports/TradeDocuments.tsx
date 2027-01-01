import { useState } from "react";
import { Messages, recordLinkClass } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { downloadExecution } from "@/features/reports/reportDownload";
import { problemMessages } from "@/features/reports/reportProblems";
import { type TradeDocument, type TradeDocuments, useRetryReportExecutionMutation } from "@/features/reports/reportsApi";

/**
 * adviser-portal-reports D126, D127: the confirmation and the cancellation notice of a fill. A document that was made
 * downloads; one being made says so; one that could not be made says so, with "Make again" for a TenantAdmin.
 * Nothing when the fill has neither.
 */
export function TradeDocumentsList({ documents, tenantAdmin }: { documents?: TradeDocuments | null; tenantAdmin: boolean }) {
  if (!documents || (!documents.confirmation && !documents.cancellation)) {
    return null;
  }

  return (
    <div className="flex flex-col gap-1">
      {documents.confirmation ? <TradeDocumentItem name="Confirmation" document={documents.confirmation} tenantAdmin={tenantAdmin} /> : null}
      {documents.cancellation
        ? <TradeDocumentItem name="Cancellation notice" document={documents.cancellation} tenantAdmin={tenantAdmin} />
        : null}
    </div>
  );
}

/**
 * One document, by its name. A reader who may not download it reads its state (adviser-portal-fund-pricing-errors PE23). `words` are
 * those of a document whose page says its state in sentences of its own (adviser-portal-fund-tax-statements TS19).
 */
export function TradeDocumentItem({
  name,
  document,
  tenantAdmin,
  mayDownload = true,
  words = { made: `${name}: Made`, beingMade: `${name}: Being made`, failed: `${name}: Could not be made` },
}: {
  name: string;
  document: TradeDocument;
  tenantAdmin: boolean;
  mayDownload?: boolean;
  words?: { made: string; beingMade: string; failed: string };
}) {
  const [retry, { isLoading }] = useRetryReportExecutionMutation();
  const [messages, setMessages] = useState<string[]>([]);
  const [downloadError, setDownloadError] = useState(false);

  async function onDownload() {
    setDownloadError(!(await downloadExecution(document.executionId)));
  }

  async function onRetry() {
    try {
      await retry(document.executionId).unwrap();
      setMessages([]);
    } catch (error: unknown) {
      const problems = problemMessages(error);
      setMessages(problems.length > 0 ? problems : [`The ${name.toLowerCase()} could not be made again.`]);
    }
  }

  if (document.status === "Succeeded" && !mayDownload) {
    return <span>{words.made}</span>;
  }

  if (document.status === "Succeeded") {
    return (
      <div className="flex flex-col gap-1">
        <button type="button" className={`${recordLinkClass} self-start text-left`} onClick={() => void onDownload()}>
          {name}
        </button>
        {downloadError ? <p className="text-sm">Download not available.</p> : null}
      </div>
    );
  }

  if (document.status === "Failed") {
    return (
      <div className="flex flex-col gap-1">
        <span className="text-status-attention-foreground">{words.failed}</span>
        {tenantAdmin ? (
          <div>
            <Button type="button" size="sm" variant="outline" disabled={isLoading} onClick={() => void onRetry()}>
              Make again
            </Button>
          </div>
        ) : null}
        <Messages messages={messages} />
      </div>
    );
  }

  return <span className="text-muted-foreground">{words.beingMade}</span>;
}
