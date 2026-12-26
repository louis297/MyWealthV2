import { type ReactNode, useState } from "react";
import { Messages, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { numberOf } from "@/features/managedFunds/formParts";

/** A field of a dialog. `name` is the name the server gives a 400 of it; `missing` is said when it is empty. */
export type DialogField = { name: string; label: string; kind: "text" | "number" | "date"; missing: string; maxLength?: number };

/**
 * The one dialog of the pages of a fund: a question with its sentences and its fields. Every field is required. `send` makes the
 * call. A 400 stays in the dialog, at its field or over the buttons; after a call that worked the dialog closes. A 409 of a
 * `rowVersion` closes it and calls `onConflict`, for the page to read its record again.
 */
export function FundDialog({
  title,
  sentences,
  fields = [],
  action,
  dismiss = "Cancel",
  send,
  onDone,
  onConflict,
  onClose,
  children,
}: {
  title: string;
  sentences: string[];
  fields?: DialogField[];
  /** The words of the button that sends. */
  action: string;
  /** The words of the button that closes it with nothing sent. */
  dismiss?: string;
  send: (values: Record<string, string>) => Promise<unknown>;
  onDone?: () => void;
  onConflict?: () => void;
  onClose: () => void;
  children?: ReactNode;
}) {
  const [values, setValues] = useState<Record<string, string>>({});
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);

  async function onConfirm() {
    const trimmed = Object.fromEntries(fields.map((field) => [field.name, (values[field.name] ?? "").trim()]));
    const missing = fields.filter((field) => (field.kind === "number" ? numberOf(trimmed[field.name]) === null : trimmed[field.name] === ""));
    if (missing.length > 0) {
      setProblems({ fields: Object.fromEntries(missing.map((field) => [field.name, [field.missing]])), general: [] });
      return;
    }
    setProblems(noProblems);
    setBusy(true);
    try {
      await send(trimmed);
      onDone?.();
      onClose();
    } catch (error: unknown) {
      if (onConflict && isConflict(error)) {
        onConflict();
        onClose();
        return;
      }
      setProblems(problemsOf(error, fields.map((field) => field.name)));
      setBusy(false);
    }
  }

  return (
    <Dialog open onOpenChange={(next) => (next ? undefined : onClose())}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          {sentences.map((sentence) => (
            <p key={sentence} className="text-sm text-muted-foreground">{sentence}</p>
          ))}
        </DialogHeader>
        {children}
        {fields.map((field) => {
          const id = `fund-dialog-${field.name}`;
          const set = (value: string) => setValues((current) => ({ ...current, [field.name]: value }));
          return field.kind !== "text" ? (
            <div key={field.name} className="flex flex-col gap-1">
              <TextField
                id={id} label={field.label} {...(field.kind === "date" ? { type: "date" } : { inputMode: "decimal" as const })}
                value={values[field.name] ?? ""} onChange={(event) => set(event.target.value)}
              />
              <FieldMessages messages={problems.fields[field.name]} />
            </div>
          ) : (
            <Field key={field.name} width="full">
              <FieldLabel htmlFor={id}>{field.label}</FieldLabel>
              <Textarea id={id} maxLength={field.maxLength} value={values[field.name] ?? ""} onChange={(event) => set(event.target.value)} />
              <FieldMessages messages={problems.fields[field.name]} />
            </Field>
          );
        })}
        <Messages messages={problems.general} />
        <DialogFooter>
          <Button type="button" variant="outline" disabled={busy} onClick={onClose}>
            {dismiss}
          </Button>
          <Button type="button" disabled={busy} onClick={() => void onConfirm()}>
            {action}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
