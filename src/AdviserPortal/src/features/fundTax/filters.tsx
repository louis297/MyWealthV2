import { type ReactNode, useEffect, useState } from "react";
import { TextField } from "@/components/portal";
import { FieldMessages } from "@/features/dueDiligence/problems";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";

/**
 * A filter with the messages of its 400 under it (adviser-portal-fund-income FI19). It is as wide as the page below 640 px, as a field of the filter bar is, and
 * keeps its place on the line of the others when it has a message.
 */
export function Filter({ messages, children }: { messages?: string[]; children: ReactNode }) {
  return (
    <div data-slot="form-part" className="flex w-full flex-col gap-1 self-start sm:w-auto">
      {children}
      <FieldMessages messages={messages} />
    </div>
  );
}

/** The tax year is typed, so it is sent once the typing stops. It follows the address when that changes from elsewhere. */
export function TaxYearField({ id, value, onChange }: { id: string; value: string; onChange: (value: string) => void }) {
  const [text, setText] = useState(value);
  const [followed, setFollowed] = useState(value);
  const typed = useDebouncedValue(text, 300);
  if (value !== followed) {
    setFollowed(value);
    setText(value);
  }
  useEffect(() => {
    if (typed === text && typed.trim() !== value) {
      onChange(typed.trim());
    }
    // Only the end of the typing sends it: an address that changed from elsewhere is not written over.
  }, [typed]);
  return <TextField id={id} width="short" inputMode="numeric" label="Tax year" value={text} onChange={(event) => setText(event.target.value)} />;
}
