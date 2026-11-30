import { useState } from "react";
import { Messages, Muted, Page, PageHeading, Section, TextField } from "@/components/portal";
import { Alert, AlertDescription } from "@/components/ui/alert";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { changeKind, opensAtText } from "@/features/periodClose/closedPeriod";
import { useChangeCloseDateMutation } from "@/features/periodClose/periodCloseApi";
import { NoteDialog } from "@/features/statementLines/NoteDialog";
import { useClosedThrough } from "@/features/periodClose/useClosedThrough";
import { lastFinalDay } from "@/shared/time/days";

const noteLimit = 200;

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

/** adviser-portal-period-close CL1–CL9: the close date, the change form and the list of changes. TenantAdmin. */
export function PeriodClosePage() {
  const { closedThrough: current, loaded } = useClosedThrough(true);
  const [date, setDate] = useState("");
  const [note, setNote] = useState("");
  const [reviewing, setReviewing] = useState(false);
  const [fieldErrors, setFieldErrors] = useState<FieldErrors>({});
  const [messages, setMessages] = useState<string[]>([]);
  const [done, setDone] = useState<string | null>(null);
  const [removing, setRemoving] = useState(false);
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
    }
  }

  /** CL8: `closedThrough` null opens every period; the note is required. */
  async function onRemove(why: string) {
    try {
      await changeCloseDate({ closedThrough: null, note: why }).unwrap();
      setDone("The close date was removed.");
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
            {current ? (
              <Button type="button" variant="outline" size="sm" className="self-start" onClick={() => setRemoving(true)}>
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
                label="Close through"
                type="date"
                max={latest}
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
                <div className="flex gap-2">
                  <Button type="button" disabled={isLoading} onClick={() => void onConfirm()}>
                    Confirm
                  </Button>
                  <Button type="button" variant="outline" disabled={isLoading} onClick={() => setReviewing(false)}>
                    Edit
                  </Button>
                </div>
              </div>
            ) : (
              <Button type="button" className="self-start" onClick={onReview}>
                Review
              </Button>
            )}
            <Muted>
              Closing does not check the ledger. If you are not sure the period is right, ask the platform team to run
              the ledger check first: a holding with a fault in a closed period cannot be repaired until the date is
              moved back.
            </Muted>
          </CardContent>
        </Card>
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
