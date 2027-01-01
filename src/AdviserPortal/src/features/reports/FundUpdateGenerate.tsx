import { type FormEvent, useState } from "react";
import { Link } from "react-router";
import { FormActions, Messages, Muted, recordLinkClass, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { useGetFundUpdateQuartersQuery } from "@/features/fundUpdates/fundUpdatesApi";
import { noQuarterEnded, notReadyWords } from "@/features/fundUpdates/fundUpdateText";
import { useGetManagedFundsQuery } from "@/features/managedFunds/managedFundsApi";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportMutation } from "@/features/reports/reportsApi";

const useFunds = () => useGetManagedFundsQuery({ enabledOnly: false, page: undefined, pageSize: 100 });

/**
 * adviser-portal-fund-update UP34: the form of the Fund Update on `/reports`. It offers the funds with a unit and the quarter ends of the
 * one chosen, and does not ask for a quarter end that is not ready.
 */
export function FundUpdateGenerate({ reportId, onQueued }: { reportId: string; onQueued?: (executionId: string) => void }) {
  const [chosenFund, setChosenFund] = useState("");
  const [chosenQuarter, setChosenQuarter] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const funds = useFunds();
  const items = (funds.data?.items ?? []).filter((fund) => fund.unit !== null);
  const fundId = chosenFund || (items.length === 1 ? items[0].id : "");
  const quarters = useGetFundUpdateQuartersQuery({ fundId, pageSize: 100 }, { skip: !fundId, refetchOnMountOrArgChange: true });
  // The quarter ends of the fund that is chosen now, not those of the one before it.
  const ofFund = quarters.currentData?.items;
  const quarter = ofFund?.find((item) => item.quarterEnd === chosenQuarter) ?? ofFund?.find((item) => item.ready) ?? ofFund?.at(0);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!quarter) {
      return;
    }
    try {
      const created = await requestReport({ reportId, parameters: { managedFundId: fundId, quarterEnd: quarter.quarterEnd } }).unwrap();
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
      {funds.isSuccess && items.length === 0 ? <Muted>Your firm has no managed fund with a unit.</Muted> : null}
      {items.length > 0 ? (
        <SelectField
          id={`fund-update-fund-${reportId}`} label="Fund" width="long" value={fundId} required
          onChange={(event) => {
            setChosenFund(event.target.value);
            setChosenQuarter("");
          }}
        >
          <SelectItem value="">Select a fund</SelectItem>
          {items.map((fund) => <SelectItem key={fund.id} value={fund.id}>{`${fund.name}${fund.status === "Closed" ? " (closed)" : ""}`}</SelectItem>)}
        </SelectField>
      ) : null}
      {quarters.isError ? <Muted>The quarter ends of the fund could not be read.</Muted> : null}
      {ofFund?.length === 0 ? <Muted>{noQuarterEnded}</Muted> : null}
      {ofFund && quarter ? (
        <>
          <SelectField
            id={`fund-update-quarter-${reportId}`} label="Quarter end" value={quarter.quarterEnd} required
            onChange={(event) => setChosenQuarter(event.target.value)}
          >
            {ofFund.map(({ quarterEnd, ready }) => (
              <SelectItem key={quarterEnd} value={quarterEnd}>{`${quarterEnd}${ready ? "" : ", not ready"}`}</SelectItem>
            ))}
          </SelectField>
          {quarter.notReady ? <Muted>{notReadyWords[quarter.notReady] ?? quarter.notReady}</Muted> : null}
          <p className="text-sm">
            <Link to={`/managed-funds/${fundId}/fund-updates/${quarter.quarterEnd}`} className={recordLinkClass}>Figures and release of this quarter end</Link>
          </p>
        </>
      ) : null}
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading || !quarter?.ready}>Generate now</Button>
      </FormActions>
    </form>
  );
}

/** The report, which History knows by its code: another report of a fund has the same two parameters. */
export const fundUpdateCode = "fund-update";

/** The fund and the quarter end of a run, in History. A run has the id of the fund only, so its name is that of the list of the funds. */
export function FundOfUpdate({ parameters: { managedFundId, quarterEnd } }: { parameters: Record<string, unknown> }) {
  const fund = useFunds().data?.items.find(({ id }) => id === managedFundId);
  return <>{fund ? `${fund.name}, quarter to ${String(quarterEnd)}` : `Quarter to ${String(quarterEnd)}`}</>;
}
