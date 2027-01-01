import { type FormEvent, useState } from "react";
import { FormActions, Messages } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { TaxYearOfFunds, useReportableTaxYear } from "@/features/reports/FundTaxStatementGenerate";
import { BatchUnderForm } from "@/features/reports/ReportBatchGenerate";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportBatchMutation } from "@/features/reports/reportsApi";

/**
 * adviser-portal-fund-tax-statements TS35: the batch of the Fund Tax Statement, for every customer with a tax line of a managed fund in
 * the tax year. Nobody turns it on or off, so it is not among the reports of D121. On 202 the batch is shown under the form.
 */
export function FundTaxStatementBatchGenerate({ reportId, reportName }: { reportId: string; reportName: string }) {
  const choice = useReportableTaxYear();
  const [messages, setMessages] = useState<string[]>([]);
  const [batchId, setBatchId] = useState<string | null>(null);
  const [requestBatch, { isLoading }] = useRequestReportBatchMutation();

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestBatch({ reportId, parameters: { taxYear: Number(choice.taxYear) } }).unwrap();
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
        <TaxYearOfFunds id={`batch-tax-year-${reportId}`} {...choice} />
        <p className="text-sm">
          One Fund Tax Statement is made for each customer who has a tax line of a managed fund in this tax year, whatever is set under
          Automatic reports. The batch is refused while a fund of the firm that attributed income in the tax year is not final for it. The
          platform stores the statements and sends none.
        </p>
        <FormActions>
          <Button type="submit" size="sm" disabled={isLoading}>Generate now</Button>
        </FormActions>
      </form>
      {batchId ? <BatchUnderForm key={batchId} batchId={batchId} reportName={reportName} /> : null}
    </>
  );
}
