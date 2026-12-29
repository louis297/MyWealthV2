import { type FormEvent, useState } from "react";
import { FormActions, Messages, Muted, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { useGetManagedFundsQuery } from "@/features/managedFunds/managedFundsApi";
import { useGetPricingErrorsQuery } from "@/features/pricingErrors/pricingErrorsApi";
import { errorDays, errorStatus } from "@/features/pricingErrors/pricingErrorText";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportMutation } from "@/features/reports/reportsApi";

/** Every status but Draft: a draft has no report (fund-pricing-errors R41). */
const reported = "Proposed,Approved,Applied,NotMaterial";

/**
 * adviser-portal-fund-pricing-errors PE37: the form of the Pricing Error Report on `/reports`. No read lists the errors of every
 * fund, so the fund is chosen first; only the error is sent.
 */
export function PricingErrorGenerate({ reportId, onQueued }: { reportId: string; onQueued?: (executionId: string) => void }) {
  const [chosenFund, setChosenFund] = useState("");
  const [errorId, setErrorId] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const funds = useGetManagedFundsQuery({ enabledOnly: false, page: undefined, pageSize: 100 });
  const items = funds.data?.items ?? [];
  const fundId = chosenFund || (items.length === 1 ? items[0].id : "");
  const errors = useGetPricingErrorsQuery({ fundId, status: reported, pageSize: 100 }, { skip: !fundId });
  // The errors of the fund that is chosen now, not those of the one before it.
  const ofFund = errors.currentData?.items;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestReport({ reportId, parameters: { pricingErrorId: errorId } }).unwrap();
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
      {funds.isSuccess && items.length === 0 ? <Muted>Your firm has no managed fund.</Muted> : null}
      {items.length > 0 ? (
        <SelectField
          id={`pricing-error-fund-${reportId}`} label="Fund" width="long" value={fundId} required
          onChange={(event) => {
            setChosenFund(event.target.value);
            setErrorId("");
          }}
        >
          <SelectItem value="">Select a fund</SelectItem>
          {items.map((fund) => (
            <SelectItem key={fund.id} value={fund.id}>{fund.status === "Closed" ? `${fund.name} (closed)` : fund.name}</SelectItem>
          ))}
        </SelectField>
      ) : null}
      {errors.isError ? <Muted>The pricing errors could not be read.</Muted> : null}
      {ofFund?.length === 0 ? <Muted>This fund has no pricing error to report. A draft has no report.</Muted> : null}
      {ofFund && ofFund.length > 0 ? (
        <SelectField
          id={`pricing-error-${reportId}`} label="Pricing error" width="long" value={errorId} required
          onChange={(event) => setErrorId(event.target.value)}
        >
          <SelectItem value="">Select a pricing error</SelectItem>
          {ofFund.map((error) => (
            <SelectItem key={error.id} value={error.id}>{`${errorDays(error)} · ${errorStatus(error)}`}</SelectItem>
          ))}
        </SelectField>
      ) : null}
      <Muted>Each run prints the error as it is at that time. Ask again when more is known.</Muted>
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading || !errorId}>
          Generate now
        </Button>
      </FormActions>
    </form>
  );
}
