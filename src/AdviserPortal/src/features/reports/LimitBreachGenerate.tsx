import { type FormEvent, useState } from "react";
import { FormActions, Messages, Muted, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { useGetManagedFundsQuery } from "@/features/managedFunds/managedFundsApi";
import { quarterEndsNewestFirst } from "@/features/reports/quarterEnds";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportMutation } from "@/features/reports/reportsApi";

const useFunds = () => useGetManagedFundsQuery({ enabledOnly: false, page: undefined, pageSize: 100 });

/**
 * adviser-portal-fund-limits FL28: the form of the Limit Breach Report on `/reports`. It offers the quarters that have ended since the
 * start of the fund and that its limits are checked through. The server still decides.
 */
export function LimitBreachGenerate({ reportId, onQueued }: { reportId: string; onQueued?: (executionId: string) => void }) {
  const [chosenFund, setChosenFund] = useState("");
  const [chosenQuarter, setChosenQuarter] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const funds = useFunds();
  const items = funds.data?.items ?? [];
  const fund = items.length === 1 ? items[0] : items.find(({ id }) => id === chosenFund);
  const quarterEnds = fund?.limitsCheckedThrough ? quarterEndsNewestFirst(fund.startDate, fund.limitsCheckedThrough) : [];
  const quarterEnd = quarterEnds.find((day) => day === chosenQuarter) ?? quarterEnds.at(0);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!fund || !quarterEnd) {
      return;
    }
    try {
      const created = await requestReport({ reportId, parameters: { managedFundId: fund.id, quarterEnd } }).unwrap();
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
          id={`limit-breach-fund-${reportId}`} label="Fund" width="long" value={fund?.id ?? ""} required
          onChange={(event) => {
            setChosenFund(event.target.value);
            setChosenQuarter("");
          }}
        >
          <SelectItem value="">Select a fund</SelectItem>
          {items.map((item) => <SelectItem key={item.id} value={item.id}>{`${item.name}${item.status === "Closed" ? " (closed)" : ""}`}</SelectItem>)}
        </SelectField>
      ) : null}
      {quarterEnd ? (
        <SelectField
          id={`limit-breach-quarter-${reportId}`} label="Quarter ended" value={quarterEnd} required
          onChange={(event) => setChosenQuarter(event.target.value)}
        >
          {quarterEnds.map((day) => <SelectItem key={day} value={day}>{day}</SelectItem>)}
        </SelectField>
      ) : fund ? (
        <Muted>{`The limits of ${fund.name} are not checked through a quarter end yet.`}</Muted>
      ) : null}
      <Muted>
        The report prints the breaches of the investment policy limits of the quarter, and each assessment as it is when the report is made. A
        breach with no assessment is printed as not assessed. It prints no PIE requirement. Your firm sends what it downloads: the platform
        sends nothing.
      </Muted>
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading || !quarterEnd}>Generate now</Button>
      </FormActions>
    </form>
  );
}

/** The report, which History knows by its code: the Fund Update has the same two parameters. */
export const limitBreachCode = "limit-breach-report";

/** FL29: the fund and the quarter of a run, in History. A run has the id of the fund only, so its name is that of the list of the funds. */
export function FundOfLimitBreaches({ parameters: { managedFundId, quarterEnd } }: { parameters: Record<string, unknown> }) {
  const fund = useFunds().data?.items.find(({ id }) => id === managedFundId);
  return <>{fund ? `${fund.name}, quarter ended ${String(quarterEnd)}` : `Quarter ended ${String(quarterEnd)}`}</>;
}
