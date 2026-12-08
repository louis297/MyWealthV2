import { type FormEvent, useState } from "react";
import { FormActions, Messages, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { type StatementChoice, statementChoices, statementDates } from "@/features/reports/statementPeriod";
import { useRequestReportMutation } from "@/features/reports/reportsApi";
import { lastFinalDay } from "@/shared/time/days";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

function problemMessages(error: unknown): string[] {
  if (typeof error !== "object" || error === null || !("data" in error)) {
    return [];
  }
  const data = (error as { data?: { errors?: Record<string, string[]>; detail?: string } }).data;
  if (data?.errors) {
    return Object.values(data.errors).flat();
  }
  if (data?.detail) {
    return [data.detail];
  }
  return [];
}

/**
 * The statement form on the Customer page (D120, customer-statement R33): a select "Period" and a line with the two
 * days the choice sends, or two dates for "Choose dates", both required, none after the last final day. A request always
 * sends both days.
 */
export function CustomerStatementGenerate({
  reportId,
  customerId,
  onQueued,
}: {
  reportId: string;
  customerId: string;
  onQueued?: (executionId: string) => void;
}) {
  const [lastFinal] = useState(() => lastFinalDay());
  const [choice, setChoice] = useState<StatementChoice>("last-quarter");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const choosing = choice === "choose-dates";
  const dates = choosing ? { from: from || undefined, to: to || undefined } : statementDates(choice, lastFinal);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestReport({ reportId, parameters: { customerId, ...dates } }).unwrap();
      setMessages([]);
      onQueued?.(created.id);
    } catch (error: unknown) {
      if (isStatus(error, 404)) {
        setMessages(["Report is not available."]);
        return;
      }
      setMessages(problemMessages(error));
    }
  }

  return (
    <form className="flex w-full flex-col gap-3 rounded-lg bg-muted/40 p-3" onSubmit={(event) => void onSubmit(event)}>
      <Messages messages={messages} />
      <SelectField
        id={`statement-period-${reportId}`}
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
            id={`statement-from-${reportId}`}
            width="short"
            label="From"
            type="date"
            value={from}
            max={lastFinal}
            onChange={(event) => setFrom(event.target.value)}
            required
          />
          <TextField
            id={`statement-to-${reportId}`}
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
