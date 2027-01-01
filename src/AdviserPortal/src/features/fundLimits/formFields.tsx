import type { ReactNode } from "react";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { FormPart } from "@/features/managedFunds/formParts";

/** One of a few, with none chosen at the start. */
export function ChoiceField({
  name,
  label,
  options,
  value,
  messages,
  hints,
  onChange,
}: {
  name: string;
  label: string;
  options: { value: string; words: string }[];
  value: string;
  messages?: string[];
  hints?: string[];
  onChange: (value: string) => void;
}) {
  return (
    <FormPart messages={messages} hints={hints}>
      <fieldset className="flex flex-col gap-2 text-sm">
        <legend className="mb-2 font-medium">{label}</legend>
        {options.map((option) => (
          <label key={option.value} className="flex items-start gap-2">
            <input
              type="radio" name={name} className="mt-0.5 size-4 shrink-0 accent-primary" value={option.value} checked={value === option.value}
              onChange={() => onChange(option.value)}
            />
            <span>{option.words}</span>
          </label>
        ))}
      </fieldset>
    </FormPart>
  );
}

/** A text of the firm, of at most `maxLength` characters. */
export function FirmTextField({
  id,
  label,
  maxLength,
  value,
  messages,
  hints,
  onChange,
}: {
  id: string;
  label: ReactNode;
  maxLength: number;
  value: string;
  messages?: string[];
  hints?: string[];
  onChange: (value: string) => void;
}) {
  return (
    <FormPart messages={messages} hints={hints}>
      <Field width="full">
        <FieldLabel htmlFor={id}>{label}</FieldLabel>
        <Textarea id={id} maxLength={maxLength} value={value} onChange={(event) => onChange(event.target.value)} />
      </Field>
    </FormPart>
  );
}
