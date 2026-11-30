import type { ChangeEvent } from "react";
import { TextField } from "@/components/portal";
import { bookedAtRefusal, localInputValue, opensAt, opensAtText } from "@/features/periodClose/closedPeriod";

/**
 * D19 and adviser-portal-period-close CL10, CL11: the "Booked at" input of an External account. With a close date it
 * has a hint and the first open instant, in local time, as its `min`; a refusal is shown under it.
 */
export function BookedAtInput({
  id,
  value,
  onChange,
  closedThrough,
  errors,
  required,
  onRefused,
}: {
  id: string;
  value: string;
  onChange: (event: ChangeEvent<HTMLInputElement>) => void;
  closedThrough: string | null;
  errors?: string[];
  required?: boolean;
  /**
   * In a `<form>` the browser checks the `min` before the submit handler runs. The input then gives the refusal of
   * CL11 here and keeps the browser's own bubble away, so the message is the same as on a form without one.
   */
  onRefused?: (message: string) => void;
}) {
  const hintId = `${id}-closed`;
  const errorId = `${id}-error`;
  const failed = (errors?.length ?? 0) > 0;
  const describedBy = [failed ? errorId : null, closedThrough ? hintId : null].filter(Boolean).join(" ");
  return (
    <div className="flex flex-col gap-2">
      <TextField
        id={id}
        label="Booked at"
        type="datetime-local"
        value={value}
        onChange={onChange}
        min={closedThrough ? localInputValue(opensAt(closedThrough)) : undefined}
        required={required}
        aria-describedby={describedBy || undefined}
        aria-invalid={failed ? true : undefined}
        onInvalid={(event) => {
          const refused = bookedAtRefusal(event.currentTarget.value, closedThrough);
          if (refused && onRefused) {
            event.preventDefault();
            onRefused(refused);
          }
        }}
      />
      {failed ? (
        <p id={errorId} className="text-sm text-destructive">
          {errors!.join(" ")}
        </p>
      ) : null}
      {closedThrough ? (
        <p id={hintId} className="text-sm text-muted-foreground">
          {`Closed through ${closedThrough} UTC. Use ${opensAtText(closedThrough)} or later.`}
        </p>
      ) : null}
    </div>
  );
}
