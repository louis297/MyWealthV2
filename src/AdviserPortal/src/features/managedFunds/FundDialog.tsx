import { type ReactNode, useState } from "react";
import { Messages, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { numberOf } from "@/features/managedFunds/formParts";

/** An option of a choice. One that cannot be chosen now says why. */
type DialogOption = { value: string; label: string; refused?: string | false };

/**
 * A field of a dialog. `name` is the name the server gives a 400 of it; `missing` is said when it is empty, and a field with no
 * `missing` may stay empty. `start` is what it holds when the dialog opens.
 */
export type DialogField = {
  name: string;
  label: string;
  missing?: string;
  start?: string;
  maxLength?: number;
} & (
  | { kind: "text" | "number" }
  /** `min` and `max` are the first and the last day that the field offers. The server still decides. */
  | { kind: "date"; min?: string; max?: string }
  | { kind: "choice"; options: DialogOption[] }
);

/** A choice of one of a few options, with none chosen at the start. */
function Choice({
  field,
  value,
  messages,
  onChange,
}: {
  field: Extract<DialogField, { kind: "choice" }>;
  value: string;
  messages?: string[];
  onChange: (value: string) => void;
}) {
  return (
    <fieldset className="flex flex-col gap-2 text-sm">
      <legend className="mb-2 font-medium">{field.label}</legend>
      {field.options.map((option) => (
        <div key={option.value} className="flex flex-col gap-1">
          <label className="flex items-start gap-2">
            <input
              type="radio" name={`fund-dialog-${field.name}`} className="mt-0.5 size-4 shrink-0 accent-primary" value={option.value}
              checked={value === option.value} disabled={Boolean(option.refused)} onChange={() => onChange(option.value)}
            />
            <span>{option.label}</span>
          </label>
          {option.refused ? <p className="pl-6 text-xs text-muted-foreground">{option.refused}</p> : null}
        </div>
      ))}
      <FieldMessages messages={messages} />
    </fieldset>
  );
}

/**
 * The one dialog of the pages of a fund: a question with its sentences and its fields, and `note` under them. `send` makes the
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
  note,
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
  note?: string;
}) {
  const [values, setValues] = useState<Record<string, string>>(() =>
    Object.fromEntries(fields.map((field) => [field.name, field.start ?? ""])),
  );
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);

  async function onConfirm() {
    const trimmed = Object.fromEntries(fields.map((field) => [field.name, (values[field.name] ?? "").trim()]));
    const missing = fields.flatMap((field) => {
      const isEmpty = field.kind === "number" ? numberOf(trimmed[field.name]) === null : trimmed[field.name] === "";
      return field.missing && isEmpty ? [[field.name, [field.missing]]] : [];
    });
    if (missing.length > 0) {
      setProblems({ fields: Object.fromEntries(missing), general: [] });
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
          if (field.kind === "choice") {
            return <Choice key={field.name} field={field} value={values[field.name]} messages={problems.fields[field.name]} onChange={set} />;
          }
          return field.kind !== "text" ? (
            <div key={field.name} className="flex flex-col gap-1">
              <TextField
                id={id} label={field.label} {...(field.kind === "date" ? { type: "date", min: field.min, max: field.max } : { inputMode: "decimal" as const })}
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
        {note ? <p className="text-sm text-muted-foreground">{note}</p> : null}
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
