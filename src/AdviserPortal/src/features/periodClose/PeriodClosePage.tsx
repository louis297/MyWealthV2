import { useState } from "react";
import { Link } from "react-router";
import { FormActions, Messages, Muted, Page, PageHeading, recordLinkClass, Section, TextField } from "@/components/portal";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { changeKind, nextValuationRunText, opensAtText } from "@/features/periodClose/closedPeriod";
import { useChangeCloseDateMutation, useGetCloseDateChangesQuery } from "@/features/periodClose/periodCloseApi";
import { NoteDialog } from "@/features/statementLines/NoteDialog";
import { useClosedThrough } from "@/features/periodClose/useClosedThrough";
import { useStoredDays } from "@/features/periodClose/storedThrough";
import { Pager } from "@/shared/components/Pager";
import { lastFinalDay } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";

const noteLimit = 200;
const pageSize = 20;

type FieldErrors = { closedThrough?: string[]; note?: string[] };

/** CL7: a 400 is shown at its field by the key the server sends; anything else goes above the form. */
function problemOf(error: unknown): { fields: FieldErrors; messages: string[] } {
  if (typeof error !== "object" || error === null) {
    return { fields: {}, messages: [] };
  }
  if ("status" in error && error.status === 403) {
    return { fields: {}, messages: ["Only a firm administrator can change the close date."] };
  }
  const data = (error as { data?: { errors?: Record<string, string[]>; detail?: string } }).data;
  const fields: FieldErrors = {};
  const messages: string[] = [];
  for (const [key, values] of Object.entries(data?.errors ?? {})) {
    if (key.toLowerCase() === "closedthrough") {
      fields.closedThrough = values;
    } else if (key.toLowerCase() === "note") {
      fields.note = values;
    } else {
      messages.push(...values);
    }
  }
  if (!data?.errors && data?.detail) {
    messages.push(data.detail);
  }
  if (!data?.errors && !data?.detail) {
    messages.push("The change failed. Check the details and try again.");
  }
  return { fields, messages };
}

function FieldMessage({ id, messages }: { id: string; messages?: string[] }) {
  return messages && messages.length > 0 ? (
    <p id={id} className="text-sm text-destructive">
      {messages.join(" ")}
    </p>
  ) : null;
}

/** CL2: the close date now, from the Tenant item. */
function CloseDateLine({ closedThrough }: { closedThrough: string | null }) {
  if (!closedThrough) {
    return <p className="text-sm">No period is closed.</p>;
  }
  return (
    <div className="flex flex-col gap-1">
      <p className="text-sm font-medium">{`Closed through ${closedThrough} UTC.`}</p>
      <p className="text-sm text-muted-foreground">
        {`No transaction can be entered or reversed with a booked time before ${opensAtText(closedThrough)}.`}
      </p>
    </div>
  );
}

/**
 * Stored days SD10: under the close date, for a firm with at least one External account, what is stored and what the
 * close date can still do. `storedThrough` is the stored-through date of the firm, or null.
 */
function StoredDaysLine({ closedThrough, storedThrough }: { closedThrough: string; storedThrough: string | null }) {
  const text =
    storedThrough === null
      ? `No day of an External account is stored yet. The close date can still be moved back to any date, or removed. The valuation run stores the closed days of External accounts once a day at 13:00 UTC, next at ${nextValuationRunText()}. After that the close date cannot be moved back before a stored day.`
      : storedThrough < closedThrough
        ? `External accounts are stored through ${storedThrough} UTC. The close date can be moved back to ${storedThrough} and no further, and it cannot be removed. The valuation run stores the later closed days once a day at 13:00 UTC, next at ${nextValuationRunText()}.`
        : `External accounts are stored through ${storedThrough} UTC, the close date. The close date cannot be moved back, and it cannot be removed. Correct a mistake in the closed period with a new transaction in the open period.`;
  return <p className="text-sm">{text}</p>;
}

function utcDateText(date: string | null) {
  return date ? `${date} UTC` : "None";
}

/** CL9: the changes, the newest first as the server gives them, 20 to a page. */
function ChangesList({ page, onPage }: { page: number; onPage: (page: number) => void }) {
  const { data, isLoading } = useGetCloseDateChangesQuery({ page, pageSize });
  if (isLoading || !data) {
    return <Muted>Loading…</Muted>;
  }
  if (data.totalCount === 0) {
    return <Muted>The close date has never been changed.</Muted>;
  }
  return (
    <>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Changes">
            <TableHeader>
              <TableRow>
                <TableHead>Changed</TableHead>
                <TableHead>Change</TableHead>
                <TableHead>From</TableHead>
                <TableHead>To</TableHead>
                <TableHead>Note</TableHead>
                <TableHead>By</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {data.items.map((item) => (
                <TableRow key={item.id}>
                  <TableCell>{formatInstant(item.changedAt)}</TableCell>
                  <TableCell>{item.kind === "Reopen" ? "Reopening" : "Close"}</TableCell>
                  <TableCell>{utcDateText(item.closedThroughBefore)}</TableCell>
                  <TableCell>{utcDateText(item.closedThroughAfter)}</TableCell>
                  <TableCell className="whitespace-normal">{item.note ?? "—"}</TableCell>
                  <TableCell>{item.changedBy.name}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      {data.totalCount > pageSize ? (
        <Pager page={page} pageSize={pageSize} totalCount={data.totalCount} onPage={onPage} />
      ) : null}
    </>
  );
}

/** adviser-portal-period-close CL1–CL9: the close date, the change form and the list of changes. TenantAdmin. */
export function PeriodClosePage() {
  const { closedThrough: current, loaded } = useClosedThrough(true);
  const stored = useStoredDays(current, loaded);
  // Stored days SD11-SD13: the floor of a reopening and the sentences of a firm with an External account. While the
  // read has not answered, or when it failed, the page is as it was (SD15).
  const floor = stored.status === "done" ? stored.storedThrough : null;
  const withExternal = stored.status === "done" && stored.hasExternal;
  const [date, setDate] = useState("");
  const [note, setNote] = useState("");
  const [reviewing, setReviewing] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});
  const [messages, setMessages] = useState<string[]>([]);
  const [done, setDone] = useState<string | null>(null);
  const [removing, setRemoving] = useState(false);
  const [page, setPage] = useState(1);
  const [changeCloseDate, { isLoading }] = useChangeCloseDateMutation();

  const latest = lastFinalDay();
  const kind = date ? changeKind(current, date) : null;
  const reopening = kind === "Reopen";
  const noteLabel = reopening ? "Why (required)" : "Note (optional)";

  function edit() {
    setReviewing(false);
    setDone(null);
  }

  function onReview() {
    const errors: FieldErrors = {};
    if (!date) {
      errors.closedThrough = ["Choose a date."];
    } else if (date > latest) {
      errors.closedThrough = [`Choose ${latest} or earlier. A day can be closed two days after it ends (UTC).`];
    } else if (floor !== null && date < floor) {
      errors.closedThrough = [
        `Choose ${floor} or later. External accounts are stored through ${floor} UTC, and the close date cannot be moved back before a stored day.`,
      ];
    } else if (date === current) {
      errors.closedThrough = [`The period is already closed through ${current}.`];
    }
    const trimmed = note.trim();
    if (reopening && trimmed.length === 0) {
      errors.note = ["Say why the close date moves back."];
    } else if (trimmed.length > noteLimit) {
      errors.note = [`The note can have at most ${noteLimit} characters.`];
    }
    setFieldErrors(errors);
    setMessages([]);
    setDone(null);
    setReviewing(!errors.closedThrough && !errors.note);
  }

  async function onConfirm() {
    const trimmed = note.trim();
    try {
      await changeCloseDate({ closedThrough: date, note: trimmed.length === 0 ? null : trimmed }).unwrap();
      setDone(kind === "Close" ? `Closed through ${date} UTC.` : `The close date is now ${date} UTC.`);
      setPage(1);
      setDate("");
      setNote("");
      setFieldErrors({});
      setMessages([]);
      setReviewing(false);
    } catch (error: unknown) {
      const result = problemOf(error);
      setFieldErrors(result.fields);
      setMessages(result.messages);
      setReviewing(false);
      // SD14: a refusal of the date may come from a day stored since the page read the accounts.
      if (result.fields.closedThrough) {
        stored.refetch();
      }
    }
  }

  /** CL8: `closedThrough` null opens every period; the note is required. */
  async function onRemove(why: string) {
    try {
      await changeCloseDate({ closedThrough: null, note: why }).unwrap();
      setDone("The close date was removed.");
      setPage(1);
      setMessages([]);
    } catch (error: unknown) {
      const result = problemOf(error);
      setDone(null);
      setMessages([...result.messages, ...(result.fields.closedThrough ?? []), ...(result.fields.note ?? [])]);
    }
    setRemoving(false);
  }

  return (
    <Page className="max-w-3xl">
      <PageHeading title="Period close" />
      <Section title="Close date">
        <Card>
          <CardContent className="flex flex-col gap-3">
            {loaded ? <CloseDateLine closedThrough={current} /> : <Muted>Loading…</Muted>}
            {current && stored.status === "done" && stored.hasExternal ? (
              <StoredDaysLine closedThrough={current} storedThrough={stored.storedThrough} />
            ) : null}
            {stored.status === "failed" ? (
              <Muted>
                The stored days of External accounts could not be read. A date that is too early is still refused when
                you confirm.
              </Muted>
            ) : null}
            {current && floor === null ? (
              <Button type="button" variant="outline" size="sm" onClick={() => setRemoving(true)}>
                Remove the close date
              </Button>
            ) : null}
          </CardContent>
        </Card>
      </Section>
      <Section title="Change the close date">
        <Card>
          <CardContent className="flex flex-col gap-4">
            {done ? (
              <Alert>
                <AlertDescription>{done}</AlertDescription>
              </Alert>
            ) : null}
            <Messages messages={messages} />
            <div className="flex flex-col gap-2">
              <TextField
                id="period-close-date"
                width="short"
                label="Close through"
                type="date"
                max={latest}
                min={floor ?? undefined}
                value={date}
                aria-describedby="period-close-date-error period-close-date-kind period-close-date-help"
                aria-invalid={fieldErrors.closedThrough ? true : undefined}
                onChange={(event) => {
                  setDate(event.target.value);
                  edit();
                }}
              />
              <FieldMessage id="period-close-date-error" messages={fieldErrors.closedThrough} />
              {kind && date ? (
                <p id="period-close-date-kind" className="text-sm">
                  {kind === "Close"
                    ? `Closes everything booked before ${opensAtText(date)}.`
                    : `Moves the close date back. Transactions booked from ${opensAtText(date)} on can be entered and reversed again.`}
                </p>
              ) : null}
              <p id="period-close-date-help" className="text-sm text-muted-foreground">
                {`Dates are UTC days. The latest day you can close is ${latest}: a day can be closed two days after it ends. To close a New Zealand tax year, close through its 31 March.`}
              </p>
            </div>
            <div className="flex flex-col gap-2">
              <TextField
                id="period-close-note"
                width="full"
                label={noteLabel}
                value={note}
                aria-describedby="period-close-note-error"
                aria-invalid={fieldErrors.note ? true : undefined}
                onChange={(event) => {
                  setNote(event.target.value);
                  edit();
                }}
              />
              <FieldMessage id="period-close-note-error" messages={fieldErrors.note} />
            </div>
            {reviewing && date ? (
              <div className="flex flex-col gap-3">
                <p className="text-sm font-medium">
                  {kind === "Close"
                    ? `Close through ${date} UTC. No transaction can then be entered or reversed with a booked time before ${opensAtText(date)}. The change is recorded with your name.`
                    : `Move the close date back from ${current} UTC to ${date} UTC. Transactions booked from ${opensAtText(date)} on can be entered and reversed again. The change is recorded with your name and your note.`}
                </p>
                {kind === "Close" && withExternal ? (
                  <p className="text-sm">
                    {`The valuation run then stores the closed days of External accounts, next at ${nextValuationRunText()}. After that the close date cannot be moved back before those days.`}
                  </p>
                ) : null}
                <FormActions>
                  <Button type="button" disabled={isLoading} onClick={() => void onConfirm()}>
                    Confirm
                  </Button>
                  <Button type="button" variant="outline" disabled={isLoading} onClick={() => setReviewing(false)}>
                    Edit
                  </Button>
                </FormActions>
              </div>
            ) : (
              <FormActions>
                <Button type="button" onClick={onReview}>
                  Review
                </Button>
              </FormActions>
            )}
            <Muted>
              {/* Stored days SD13: a firm with an External account is told when a close can still be undone. */}
              {withExternal
                ? "A close can be undone until the valuation run has stored its days, which it does once a day at 13:00 UTC. "
                : null}
              {/* adviser-portal-ledger-check LC16: a link to the check; the page reads no check. */}
              Closing does not check the ledger.{" "}
              <Link to="/ledger-check" className={recordLinkClass}>
                Run the ledger check
              </Link>{" "}
              first: a holding with a fault in a closed period cannot be corrected until the close date is moved back.
            </Muted>
          </CardContent>
        </Card>
      </Section>
      <Section title="Changes">
        <ChangesList page={page} onPage={setPage} />
      </Section>
      <NoteDialog
        open={removing}
        title="Remove the close date?"
        warning="Every period is open again: a transaction of any date can be entered and reversed. The change is recorded with your name and your note."
        label="Why"
        busy={isLoading}
        onConfirm={(why) => void onRemove(why)}
        onClose={() => setRemoving(false)}
      />
    </Page>
  );
}
