import { type FormEvent, useState } from "react";
import { FormActions, Messages, Muted, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { isNotFound } from "@/features/dueDiligence/problems";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportMutation } from "@/features/reports/reportsApi";
import { reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";

/** The tax years that can be asked for today, the latest first and selected. */
export function useReportableTaxYear() {
  const [years] = useState(() => reportableTaxYears());
  const [taxYear, setTaxYear] = useState(String(years[0]));
  return { years, taxYear, setTaxYear };
}

/**
 * The select "Tax year" of the Fund Tax Statement and of its batch. It has no mark of a closed tax year: the close date of the ledger
 * does not speak for the tax year of a fund (adviser-portal-fund-tax-statements, point 13).
 */
export function TaxYearOfFunds({ id, years, taxYear, setTaxYear }: { id: string } & ReturnType<typeof useReportableTaxYear>) {
  return (
    <SelectField id={id} width="short" label="Tax year" value={taxYear} onChange={(event) => setTaxYear(event.target.value)} required>
      {years.map((year) => <SelectItem key={year} value={String(year)}>{taxYearLabel(year)}</SelectItem>)}
    </SelectField>
  );
}

/**
 * adviser-portal-fund-tax-statements TS33: the form of the Fund Tax Statement on the customer page. Whether the tax year is final is the
 * server's to say: its message names the fund that is not.
 */
export function FundTaxStatementGenerate({
  reportId,
  customerId,
  onQueued,
}: {
  reportId: string;
  customerId: string;
  onQueued?: (executionId: string) => void;
}) {
  const choice = useReportableTaxYear();
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestReport({ reportId, parameters: { customerId, taxYear: Number(choice.taxYear) } }).unwrap();
      setMessages([]);
      onQueued?.(created.id);
    } catch (error: unknown) {
      const problems = problemMessages(error);
      setMessages(isNotFound(error) ? ["Report is not available."] : problems.length > 0 ? problems : ["The report could not be queued."]);
    }
  }

  return (
    <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
      <Messages messages={messages} />
      <TaxYearOfFunds id={`fund-tax-year-${reportId}`} {...choice} />
      <Muted>
        The statement lists the income that managed funds attributed to this customer in the tax year, with the rate, the tax and the
        credits. It is made once the tax of each of those funds is applied through the end of the tax year. Until then the request is
        refused, and the message names the fund.
      </Muted>
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading}>Generate now</Button>
      </FormActions>
    </form>
  );
}
