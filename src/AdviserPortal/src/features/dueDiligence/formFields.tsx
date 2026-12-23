import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { FieldMessages } from "@/features/dueDiligence/problems";

/** The parts of the forms of a record and of a party. */

/** The names of `all` that `chosen` holds, in the order of `all`: the order of the form. */
export function inOrder(all: { value: string }[], chosen: string[]) {
  return all.map((item) => item.value).filter((value) => chosen.includes(value));
}

/** An input that is empty is sent as null. */
export function text(value: string): string | null {
  const trimmed = value.trim();
  return trimmed === "" ? null : trimmed;
}

export function lowerFirst(text: string) {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

export function toggle(list: string[], value: string, on: boolean) {
  return on ? [...list, value] : list.filter((item) => item !== value);
}

/** A hint under a field. */
export function Hint({ children }: { children: string }) {
  return <p className="text-xs text-muted-foreground">{children}</p>;
}

export function TextAreaField({
  id,
  label,
  value,
  onChange,
  messages,
  maxLength,
  hint,
}: {
  id: string;
  label: string;
  value: string;
  onChange: (value: string) => void;
  messages?: string[];
  maxLength?: number;
  hint?: string;
}) {
  return (
    <Field width="full">
      <FieldLabel htmlFor={id}>{label}</FieldLabel>
      <Textarea id={id} value={value} maxLength={maxLength} onChange={(event) => onChange(event.target.value)} />
      {hint ? <p className="text-xs text-muted-foreground">{hint}</p> : null}
      <FieldMessages messages={messages} />
    </Field>
  );
}

/** A checkbox whose label may wrap. */
export function ChoiceBox({
  id,
  label,
  checked,
  disabled,
  onChange,
}: {
  id: string;
  label: string;
  checked: boolean;
  disabled?: boolean;
  onChange: (checked: boolean) => void;
}) {
  return (
    <div className="flex items-start gap-2 text-sm">
      <input
        id={id}
        type="checkbox"
        className="mt-0.5 size-4 shrink-0 accent-primary"
        checked={checked}
        disabled={disabled}
        onChange={(event) => onChange(event.target.checked)}
      />
      <label htmlFor={id}>{label}</label>
    </div>
  );
}

export const closedSentence: Record<string, string> = {
  Submitted: "The record is submitted. Return it to preparation to change it.",
  Approved: "The record is approved. Start a change on the Due diligence tab.",
  Declined: "The record is declined. Start a change on the Due diligence tab.",
};
