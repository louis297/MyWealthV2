import { type FormEvent, useState } from "react";
import { FormActions, Messages, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import {
  type BankAccountParameter,
  bankAccountParameter,
  reconciledBankAccount,
  useGetBankReconciliationOverviewQuery,
} from "@/features/bankReconciliations/bankReconciliationsApi";
import { inPoolOrder } from "@/features/managedFunds/fundOfRecord";
import { accountIdOf, bankAccountLabel } from "@/features/reports/reconciledAccounts";
import { useRequestReportMutation } from "@/features/reports/reportsApi";

/** D52, FU40: the client money accounts of the overview (D51) and the bank accounts of the funds, as the picker of the
 * bank reconciliation report. */
export function ClientMoneyAccountField({
  id,
  value,
  onChange,
}: {
  id: string;
  value: BankAccountParameter | null;
  onChange: (value: BankAccountParameter | null) => void;
}) {
  const { data } = useGetBankReconciliationOverviewQuery();
  const entries = inPoolOrder(data?.items ?? []);

  function choose(accountId: string) {
    const entry = entries.find((item) => reconciledBankAccount(item).id === accountId);
    onChange(entry ? bankAccountParameter(entry) : null);
  }

  return (
    <SelectField id={id} label="Client money account" width="long" value={accountIdOf(value)} onChange={(event) => choose(event.target.value)} required>
      <SelectItem value="">Select a client money account</SelectItem>
      {entries.map((entry) => (
        <SelectItem key={reconciledBankAccount(entry).id} value={reconciledBankAccount(entry).id}>
          {bankAccountLabel(entry)}
        </SelectItem>
      ))}
    </SelectField>
  );
}

/** D52, FU40: generate the bank reconciliation report for one client money account or fund bank account; no reconciliationId is sent. */
export function BankReconciliationGenerate({
  reportId,
  onQueued,
}: {
  reportId: string;
  onQueued?: (executionId: string) => void;
}) {
  const [account, setAccount] = useState<BankAccountParameter | null>(null);
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!account) {
      return;
    }

    try {
      const created = await requestReport({ reportId, parameters: account }).unwrap();
      setMessages([]);
      onQueued?.(created.id);
    } catch (error: unknown) {
      const status = typeof error === "object" && error !== null && "status" in error ? error.status : undefined;
      setMessages([status === 404 ? "Report is not available." : "The report could not be queued."]);
    }
  }

  return (
    <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
      <Messages messages={messages} />
      <ClientMoneyAccountField id={`client-money-account-${reportId}`} value={account} onChange={setAccount} />
      <FormActions>
        <Button type="submit" variant="outline" size="sm" disabled={isLoading || !account}>
          Generate now
        </Button>
      </FormActions>
    </form>
  );
}
