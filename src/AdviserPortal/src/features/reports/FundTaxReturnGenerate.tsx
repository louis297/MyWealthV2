import { type FormEvent, useState } from "react";
import { FormActions, Messages, Muted, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { useGetFundTaxYearsQuery } from "@/features/fundTax/fundTaxApi";
import { useGetManagedFundsQuery } from "@/features/managedFunds/managedFundsApi";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportMutation } from "@/features/reports/reportsApi";
import { taxYearLabel } from "@/shared/time/taxYears";

const useFunds = () => useGetManagedFundsQuery({ enabledOnly: false, page: undefined, pageSize: 100 });

/**
 * adviser-portal-fund-tax-statements TS37: the form of the Fund Tax Return Report on `/reports`. It offers what the server takes: a fund
 * with tax settings, and a tax year of it with an applied quarter (point 14).
 */
export function FundTaxReturnGenerate({ reportId, onQueued }: { reportId: string; onQueued?: (executionId: string) => void }) {
  const [chosenFund, setChosenFund] = useState("");
  const [chosenYear, setChosenYear] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const funds = useFunds();
  const items = (funds.data?.items ?? []).filter((fund) => fund.multiRatePieFrom !== null);
  const fundId = chosenFund || (items.length === 1 ? items[0].id : "");
  const years = useGetFundTaxYearsQuery({ fundId, pageSize: 100 }, { skip: !fundId });
  // The tax years of the fund that is chosen now, not those of the one before it.
  const ofFund = years.currentData?.items.filter((year) => year.through !== null);
  const taxYear = chosenYear || (ofFund?.length ? String(ofFund[0].taxYear) : "");

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestReport({ reportId, parameters: { managedFundId: fundId, taxYear: Number(taxYear) } }).unwrap();
      setMessages([]);
      onQueued?.(created.id);
    } catch (error: unknown) {
      const problems = problemMessages(error);
      setMessages(problems.length > 0 ? problems : ["The report could not be queued."]);
    }
  }

  return (
    <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
      <Messages messages={messages} />
      {funds.isError ? <Muted>The funds could not be read.</Muted> : null}
      {funds.isSuccess && items.length === 0 ? <Muted>No fund of the firm has tax settings.</Muted> : null}
      {items.length > 0 ? (
        <SelectField
          id={`fund-tax-return-fund-${reportId}`} label="Fund" width="long" value={fundId} required
          onChange={(event) => {
            setChosenFund(event.target.value);
            setChosenYear("");
          }}
        >
          <SelectItem value="">Select a fund</SelectItem>
          {items.map((fund) => <SelectItem key={fund.id} value={fund.id}>{fund.name}</SelectItem>)}
        </SelectField>
      ) : null}
      {years.isError ? <Muted>The tax years of the fund could not be read.</Muted> : null}
      {ofFund?.length === 0 ? <Muted>No quarter of this fund is applied yet.</Muted> : null}
      {ofFund && ofFund.length > 0 ? (
        <SelectField
          id={`fund-tax-return-year-${reportId}`} label="Tax year" width="long" value={taxYear} required
          onChange={(event) => setChosenYear(event.target.value)}
        >
          {ofFund.map((year) => (
            <SelectItem key={year.taxYear} value={String(year.taxYear)}>{`${taxYearLabel(year.taxYear)}${year.final ? "" : ", not final"}`}</SelectItem>
          ))}
        </SelectField>
      ) : null}
      <Muted>
        The report prints the figures of each applied quarter and, once the year is final, of the year, with the files that were made. It
        names no customer. The platform sends it to nobody.
      </Muted>
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading || !fundId || !taxYear}>Generate now</Button>
      </FormActions>
    </form>
  );
}

/** Whether `FundOfReturn` says these parameters of a run in words. */
export const namesFundOfReturn = (parameters: Record<string, unknown>) =>
  typeof parameters.managedFundId === "string" && typeof parameters.taxYear === "number";

/** The tax year and the fund of a run, in History. A run has the id of the fund only, so its name is that of the list of the funds. */
export function FundOfReturn({ parameters: { managedFundId, taxYear } }: { parameters: Record<string, unknown> }) {
  const fund = useFunds().data?.items.find(({ id }) => id === managedFundId);
  return <>{`Tax year ${String(taxYear)}${fund ? `, ${fund.name}` : ""}`}</>;
}
