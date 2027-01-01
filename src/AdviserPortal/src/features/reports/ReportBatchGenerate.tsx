import { type FormEvent, useEffect, useState } from "react";
import { Link } from "react-router";
import { useAppDispatch } from "@/app/hooks";
import { FormActions, Messages, recordLinkClass, SelectField, StatusBadge, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { problemMessages } from "@/features/reports/reportProblems";
import { isBatchActive, reportBatchStatus } from "@/features/reports/reportLabels";
import { type ReportBatch, useRequestReportBatchMutation } from "@/features/reports/reportsApi";
import { api } from "@/shared/api/api";
import { type StatementChoice, statementChoices, statementDates } from "@/features/reports/statementPeriod";
import { lastFinalDay } from "@/shared/time/days";

/** D121, D124: the batch is read again every 5 seconds while it waits or runs. */
export const batchPollEvery = 5000;

/**
 * D121 (report-batches R27): the form of a report for the customers who have it on. The select "Period" of the
 * statement form (D120), always sent as `from` and `to`. On 202 the batch is shown under the form.
 */
export function ReportBatchGenerate({ reportId, reportName }: { reportId: string; reportName: string }) {
  const [lastFinal] = useState(() => lastFinalDay());
  const [choice, setChoice] = useState<StatementChoice>("last-quarter");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [batchId, setBatchId] = useState<string | null>(null);
  const [requestBatch, { isLoading }] = useRequestReportBatchMutation();
  const choosing = choice === "choose-dates";
  const dates = choosing ? { from: from || undefined, to: to || undefined } : statementDates(choice, lastFinal);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestBatch({ reportId, parameters: { ...dates } }).unwrap();
      setMessages([]);
      setBatchId(created.id);
    } catch (error: unknown) {
      const problems = problemMessages(error);
      setMessages(problems.length > 0 ? problems : ["The batch could not be made."]);
    }
  }

  return (
    <>
      <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
        <Messages messages={messages} />
        <SelectField
          id={`batch-period-${reportId}`}
          width="short"
          label="Period"
          value={choice}
          onChange={(event) => setChoice(event.target.value as StatementChoice)}
          required
        >
          {statementChoices.map((option) => (
            <SelectItem key={option.value} value={option.value}>
              {option.label}
            </SelectItem>
          ))}
        </SelectField>
        {choosing ? (
          <>
            <TextField
              id={`batch-from-${reportId}`}
              width="short"
              label="From"
              type="date"
              value={from}
              max={lastFinal}
              onChange={(event) => setFrom(event.target.value)}
              required
            />
            <TextField
              id={`batch-to-${reportId}`}
              width="short"
              label="To"
              type="date"
              value={to}
              max={lastFinal}
              onChange={(event) => setTo(event.target.value)}
              required
            />
          </>
        ) : null}
        {dates.from && dates.to ? <p className="text-sm text-muted-foreground">{`${dates.from} to ${dates.to}`}</p> : null}
        <p className="text-sm">
          {`One ${reportName} is made for each customer who has it turned on under Automatic reports and had an account held on the platform in this period. Each customer finds theirs on their Reports page.`}
        </p>
        <FormActions>
          <Button type="submit" size="sm" disabled={isLoading}>
            Generate now
          </Button>
        </FormActions>
      </form>
      {batchId ? <BatchUnderForm key={batchId} batchId={batchId} reportName={reportName} /> : null}
    </>
  );
}

/**
 * D121: the batch just made, under its form: the report, its status, how many were made, and a link to its page. It is
 * read at once and again every 5 seconds while it waits or runs, and not after the form is gone. When it ends, the
 * lists of batches are read again.
 */
export function BatchUnderForm({ batchId, reportName }: { batchId: string; reportName: string }) {
  const dispatch = useAppDispatch();
  const [batch, setBatch] = useState<ReportBatch | null>(null);

  useEffect(() => {
    let stopped = false;
    let timer = 0;
    const read = () => {
      void fetch(`/api/reports/batches/${batchId}`, { credentials: "include" }).then(async (response) => {
        if (!response.ok || stopped) {
          return;
        }
        const read = (await response.json()) as ReportBatch;
        if (stopped) {
          return;
        }
        setBatch(read);
        if (isBatchActive(read.status)) {
          timer = window.setTimeout(readAgain, batchPollEvery);
        } else {
          dispatch(api.util.invalidateTags(["ReportBatch"]));
        }
      });
    };
    const readAgain = () => read();
    read();
    return () => {
      stopped = true;
      window.clearTimeout(timer);
    };
  }, [batchId, dispatch]);

  const badge = batch ? reportBatchStatus(batch.status) : null;
  return (
    <section aria-label="Batch" className="flex flex-wrap items-center gap-3 text-sm">
      <span className="font-medium">{reportName}</span>
      {batch && badge ? (
        <>
          <StatusBadge status={badge.status} tone={badge.tone} />
          <span>{`${batch.succeeded} of ${batch.customers} made${batch.failed > 0 ? `, ${batch.failed} failed` : ""}`}</span>
        </>
      ) : null}
      <Link to={`/reports/batches/${batchId}`} className={recordLinkClass}>
        Open batch
      </Link>
    </section>
  );
}
