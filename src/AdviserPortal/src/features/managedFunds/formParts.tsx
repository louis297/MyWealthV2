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

/**
 * What was typed as a number, or null for an empty field and for what is no number. The server says what is wrong with a null
 * where it asks for the field; where it fills a missing field with a value of its own, the form asks `numberProblems` first.
 */
export function numberOf(text: string): number | null {
  const value = Number(text);
  return text.trim() === "" || !Number.isFinite(value) ? null : value;
}

/**
 * The message at each field, by the name the server gives it, that holds something that is not a number. An empty field has one
 * only when the form asks for it.
 */
export const numberProblems = (typed: Record<string, string>, { refuseEmpty = false } = {}): Record<string, string[]> =>
  Object.fromEntries(
    Object.entries(typed)
      .filter(([, text]) => numberOf(text) === null && (refuseEmpty || text.trim() !== ""))
      .map(([name]) => [name, ["Enter a number, with no comma and no % sign."]]),
  );
