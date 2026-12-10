import { type FormEvent, useState } from "react";
import { FormActions, Messages, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportMutation } from "@/features/reports/reportsApi";
import { firmChoices, type StatementChoice, statementDates } from "@/features/reports/statementPeriod";
import { lastFinalDay } from "@/shared/time/days";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

/**
 * D129, D130 (funds-under-management-report R42, fee-income-report R41): the form of the Funds Under Management Report
 * and of the Fee Income Report on `/reports`, the reports of the firm for a period. The select
 * "Period" with "Last month" selected and a line with the two days the choice sends, or two dates for "Choose dates",
 * both required, none after the last final day. No Customer and no Adviser: the report is of the whole firm. A request
 * always sends both days.
 */
export function FundsUnderManagementGenerate({
  reportId,
  onQueued,
}: {
  reportId: string;
  onQueued?: (executionId: string) => void;
}) {
  const [lastFinal] = useState(() => lastFinalDay());
  const [choice, setChoice] = useState<StatementChoice>("last-month");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const choosing = choice === "choose-dates";
  const dates = choosing ? { from: from || undefined, to: to || undefined } : statementDates(choice, lastFinal);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestReport({ reportId, parameters: { ...dates } }).unwrap();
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
      <SelectField
        id={`funds-period-${reportId}`}
        width="short"
        label="Period"
        value={choice}
        onChange={(event) => setChoice(event.target.value as StatementChoice)}
        required
      >
        {firmChoices.map((option) => (
          <SelectItem key={option.value} value={option.value}>
            {option.label}
          </SelectItem>
        ))}
      </SelectField>
      {choosing ? (
        <>
          <TextField
            id={`funds-from-${reportId}`}
            width="short"
            label="From"
            type="date"
            value={from}
            max={lastFinal}
            onChange={(event) => setFrom(event.target.value)}
            required
          />
          <TextField
            id={`funds-to-${reportId}`}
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
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading}>
          Generate now
        </Button>
      </FormActions>
    </form>
  );
}
