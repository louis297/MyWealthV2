import type { ReactNode } from "react";
import { FieldMessages } from "@/features/dueDiligence/problems";

/** A field of a form of a fund, with its hints and the messages of its 400 under it. */
export function FormPart({ hints = [], messages, children }: { hints?: string[]; messages?: string[]; children: ReactNode }) {
  return (
    <div data-slot="form-part" className="flex flex-col gap-1">
      {children}
      {hints.map((hint) => (
        <p key={hint} className="text-xs text-muted-foreground">{hint}</p>
      ))}
      <FieldMessages messages={messages} />
    </div>
  );
}

/** What was typed as a number, or null for an empty field and for what is no number: the server says what is wrong with it. */
export function numberOf(text: string): number | null {
  const value = Number(text);
  return text.trim() === "" || !Number.isFinite(value) ? null : value;
}
