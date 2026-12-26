import { type FormEvent, useState } from "react";
import { FormActions, Messages, Muted, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { custodianRunStatusLabel, noSafekeepingSentence } from "@/features/custodianReconciliations/custodianReconciliationLabels";
import {
  reconciledSafekeepingAccount,
  type SafekeepingAccountParameter,
  safekeepingAccountParameter,
  useGetCustodianReconciliationOverviewQuery,
  useGetCustodianReconciliationsQuery,
} from "@/features/custodianReconciliations/custodianReconciliationsApi";
import { inPoolOrder } from "@/features/managedFunds/fundOfRecord";
import { accountIdOf, safekeepingAccountLabel } from "@/features/reports/reconciledAccounts";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportMutation } from "@/features/reports/reportsApi";
import { formatInstant } from "@/shared/time/instant";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

/**
 * D131: the select "Safekeeping account" of the Custodian Reconciliation Report, with the entries of the overview, or
 * the active ones only and the account a schedule was stored with (`keep`). FU40: a fund's accounts after the firm's own.
 */
export function SafekeepingAccountField({
  id,
  value,
  onChange,
  activeOnly = false,
  keep,
}: {
  id: string;
  value: SafekeepingAccountParameter | null;
  onChange: (value: SafekeepingAccountParameter | null) => void;
  activeOnly?: boolean;
  keep?: SafekeepingAccountParameter | null;
}) {
  const { data } = useGetCustodianReconciliationOverviewQuery();
  const entries = inPoolOrder(data?.items ?? []).filter((entry) => {
    const account = reconciledSafekeepingAccount(entry);
    return !activeOnly || account.isActive || account.id === accountIdOf(keep ?? null);
  });

  function choose(accountId: string) {
    const entry = entries.find((item) => reconciledSafekeepingAccount(item).id === accountId);
    onChange(entry ? safekeepingAccountParameter(entry) : null);
  }

  return (
    <SelectField id={id} label="Safekeeping account" width="long" value={accountIdOf(value)} onChange={(event) => choose(event.target.value)} required>
      <SelectItem value="">Select a safekeeping account</SelectItem>
      {entries.map((entry) => (
        <SelectItem key={reconciledSafekeepingAccount(entry).id} value={reconciledSafekeepingAccount(entry).id}>
          {safekeepingAccountLabel(entry)}
        </SelectItem>
      ))}
    </SelectField>
  );
}

/** D131: "The newest run", which sends no `reconciliationId`. */
const newestRun = "newest";

/**
 * D131 (custodian-reconciliation-report R16): the form of the Custodian Reconciliation Report on `/reports`. The select
 * "Safekeeping account" and, for an account with a run, the select "Run" with "The newest run" selected and the 20
 * newest runs of the account. Generate sends the account, and the run only when one was chosen.
 */
export function CustodianReconciliationGenerate({
  reportId,
  onQueued,
}: {
  reportId: string;
  onQueued?: (executionId: string) => void;
}) {
  const [account, setAccount] = useState<SafekeepingAccountParameter | null>(null);
  const [runId, setRunId] = useState(newestRun);
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const overview = useGetCustodianReconciliationOverviewQuery();
  const entries = overview.data?.items ?? [];
  const entry = entries.find((item) => reconciledSafekeepingAccount(item).id === accountIdOf(account));
  const hasRun = entry?.latest != null;
  const runs = useGetCustodianReconciliationsQuery(account ?? {}, { skip: !hasRun });
  const noAccount = overview.isSuccess && entries.length === 0;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!hasRun) {
      return;
    }

    try {
      const parameters = runId === newestRun ? { ...account } : { ...account, reconciliationId: runId };
      const created = await requestReport({ reportId, parameters }).unwrap();
      setMessages([]);
      onQueued?.(created.id);
    } catch (error: unknown) {
      if (isStatus(error, 404)) {
        setMessages(["Report is not available."]);
        return;
      }
      const problems = problemMessages(error);
      setMessages(problems.length > 0 ? problems : ["The report could not be queued."]);
    }
  }

  return (
    <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
      <Messages messages={messages} />
      {noAccount ? (
        <Muted>{noSafekeepingSentence}</Muted>
      ) : (
        <SafekeepingAccountField
          id={`safekeeping-account-${reportId}`}
          value={account}
          onChange={(value) => {
            setAccount(value);
            setRunId(newestRun);
          }}
        />
      )}
      {entry && !hasRun ? <Muted>No reconciliation has been run for this account yet.</Muted> : null}
      {hasRun ? (
        <SelectField id={`custodian-run-${reportId}`} width="long" label="Run" value={runId} onChange={(event) => setRunId(event.target.value)}>
          <SelectItem value={newestRun}>The newest run</SelectItem>
          {(runs.data?.items ?? []).map((run) => (
            <SelectItem key={run.id} value={run.id}>
              {`${formatInstant(run.ranAt)} · ${custodianRunStatusLabel(run)}`}
            </SelectItem>
          ))}
        </SelectField>
      ) : null}
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading || !hasRun}>
          Generate now
        </Button>
      </FormActions>
    </form>
  );
}
