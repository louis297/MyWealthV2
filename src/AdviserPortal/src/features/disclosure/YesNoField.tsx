import { useId } from "react";
import { FieldMessages } from "@/features/dueDiligence/problems";

/** A question with two answers. `null` is a question that nobody has answered yet: the page chooses neither. */
export function YesNoField({
  question,
  hint,
  value,
  messages,
  onChange,
}: {
  question: string;
  hint?: string;
  value: boolean | null;
  messages?: string[];
  onChange: (value: boolean) => void;
}) {
  const id = useId();
  return (
    <fieldset className="flex flex-col gap-2" aria-describedby={hint ? `${id}-hint` : undefined}>
      <legend className="mb-2 max-w-prose text-sm font-medium">{question}</legend>
      <div className="flex flex-wrap gap-x-6 gap-y-2">
        {[
          { label: "Yes", answer: true },
          { label: "No", answer: false },
        ].map(({ label, answer }) => (
          <label key={label} className="flex items-center gap-2 text-sm">
            <input
              type="radio"
              name={id}
              className="size-4 shrink-0 accent-primary"
              checked={value === answer}
              onChange={() => onChange(answer)}
            />
            {label}
          </label>
        ))}
      </div>
      {hint ? (
        <p id={`${id}-hint`} className="max-w-prose text-xs text-muted-foreground">
          {hint}
        </p>
      ) : null}
      <FieldMessages messages={messages} />
    </fieldset>
  );
}
