import { type FormEvent, useState } from "react";
import { FormActions, Messages, SelectField, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { SelectItem } from "@/components/ui/select";
import { type PeriodChoice, periodChoices, periodDates, periodLine } from "@/features/reports/performancePeriod";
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
 * The period form of the Performance Report on the Customer page (D116, performance-report R37): a select "Period" and
 * a line with the dates the choice sends, or two dates for "Choose dates", none after the last final day.
 */
export function CustomerPerformanceGenerate({
  reportId,
  customerId,
  onQueued,
}: {
  reportId: string;
  customerId: string;
  onQueued?: (executionId: string) => void;
}) {
  const [lastFinal] = useState(() => lastFinalDay());
  const [choice, setChoice] = useState<PeriodChoice>("last-12-months");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();
  const choosing = choice === "choose-dates";
  const dates = choosing ? { from: from || undefined, to: to || undefined } : periodDates(choice, lastFinal);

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
        id={`period-${reportId}`}
        width="short"
        label="Period"
        value={choice}
        onChange={(event) => setChoice(event.target.value as PeriodChoice)}
        required
      >
        {periodChoices.map((option) => (
          <SelectItem key={option.value} value={option.value}>
            {option.label}
          </SelectItem>
        ))}
      </SelectField>
      {choosing ? (
        <>
          <TextField
            id={`from-${reportId}`}
            width="short"
            label="From"
            type="date"
            value={from}
            max={lastFinal}
            onChange={(event) => setFrom(event.target.value)}
            required
          />
          <TextField
            id={`to-${reportId}`}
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
      {!choosing || (from && to) ? <p className="text-sm text-muted-foreground">{periodLine(dates)}</p> : null}
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading}>
          Generate now
        </Button>
      </FormActions>
    </form>
  );
}
