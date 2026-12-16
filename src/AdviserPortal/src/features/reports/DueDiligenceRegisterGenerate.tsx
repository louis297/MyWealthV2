import { type FormEvent, useState } from "react";
import { FormActions, Messages, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { problemMessages } from "@/features/reports/reportProblems";
import { useRequestReportMutation } from "@/features/reports/reportsApi";
import { addDays, utcDate } from "@/shared/time/days";

function isStatus(error: unknown, status: number) {
  return typeof error === "object" && error !== null && "status" in error && error.status === status;
}

/** D132: the latest 30 June on or before `today`. */
export function latestThirtiethOfJune(today: string): string {
  const year = Number(today.slice(0, 4));
  const thisYear = `${year}-06-30`;
  return thisYear <= today ? thisYear : `${year - 1}-06-30`;
}

/** D132: the first day of the year that ends on `to`: the day after the same day a year before. */
export function yearFrom(to: string): string {
  const [year, month, day] = to.split("-").map(Number);
  const before = new Date(Date.UTC(year - 1, month - 1, day));
  // 29 February a year before is 28 February.
  if (before.getUTCMonth() !== month - 1) {
    before.setUTCDate(0);
  }
  return addDays(before.toISOString().slice(0, 10), 1);
}

/**
 * D132 (due-diligence-file-and-register R49): the form of the Due Diligence Register on `/reports`, the register of the
 * firm. One date, "Count the year that ends on", that offers no day after today and opens with the latest 30 June on or
 * before today, and the line of the year it counts. No Customer and no Adviser: the register is of the whole firm.
 */
export function DueDiligenceRegisterGenerate({
  reportId,
  onQueued,
}: {
  reportId: string;
  onQueued?: (executionId: string) => void;
}) {
  const [today] = useState(() => utcDate());
  const [to, setTo] = useState(() => latestThirtiethOfJune(utcDate()));
  const [messages, setMessages] = useState<string[]>([]);
  const [requestReport, { isLoading }] = useRequestReportMutation();

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    try {
      const created = await requestReport({ reportId, parameters: { to } }).unwrap();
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
      <TextField
        id={`register-to-${reportId}`}
        width="short"
        label="Count the year that ends on"
        type="date"
        value={to}
        max={today}
        onChange={(event) => setTo(event.target.value)}
        required
      />
      {to ? <p className="text-sm text-muted-foreground">{`${yearFrom(to)} to ${to}`}</p> : null}
      <FormActions>
        <Button type="submit" size="sm" disabled={isLoading}>
          Generate now
        </Button>
      </FormActions>
    </form>
  );
}
