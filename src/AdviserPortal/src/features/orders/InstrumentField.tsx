import { type KeyboardEvent } from "react";
import { Field, FieldLabel } from "@/components/ui/field";
import { Input } from "@/components/ui/input";
import { cn } from "cn";

/** A row of the instrument list: the note is the quote currency of a buy, or "60 available" for a sell. */
export type InstrumentRow = { id: string; symbol: string; name: string; note: string; disabled?: boolean };

/** adviser-portal-place-order PO5: the list shows at most this many rows, and the chosen row besides. */
export const shownRows = 8;

/**
 * adviser-portal-place-order "Instrument" (PO3–PO5): one field, with the rows that match its text under it. The page
 * filters the rows it has; no call is sent for a key. adviser-portal-control-widths "The four widths": the field is
 * full, and its list is a control of the field, as wide as its input.
 */
export function InstrumentField({
  rows,
  text,
  onTextChange,
  value,
  onChoose,
  empty,
}: {
  rows: InstrumentRow[];
  text: string;
  onTextChange: (text: string) => void;
  value: string;
  onChoose: (id: string) => void;
  empty?: string;
}) {
  const needle = text.trim().toLowerCase();
  const matching = rows.filter((row) => needle === "" || `${row.symbol} ${row.name}`.toLowerCase().includes(needle));
  const first = new Set(matching.slice(0, shownRows));
  // The rows in the order sent: the first 8 that match, and the chosen row whatever the text and its place.
  const shown = rows.filter((row) => first.has(row) || row.id === value);
  const more = matching.filter((row) => !shown.includes(row)).length;

  function onKeyDown(event: KeyboardEvent<HTMLDivElement>, row: InstrumentRow) {
    if ((event.key === "Enter" || event.key === " ") && !row.disabled) {
      event.preventDefault();
      onChoose(row.id);
    }
  }

  return (
    <Field width="full">
      <FieldLabel htmlFor="order-instrument">Instrument</FieldLabel>
      <Input
        id="order-instrument"
        placeholder="Symbol or name"
        autoComplete="off"
        value={text}
        onChange={(event) => onTextChange(event.target.value)}
      />
      {empty && rows.length === 0 ? (
        <p className="text-sm text-muted-foreground">{empty}</p>
      ) : (
        <div role="listbox" aria-label="Instruments" data-control className="flex flex-col overflow-hidden rounded-md border">
          {shown.map((row) => {
            const selected = row.id === value;
            return (
              <div
                key={row.id}
                role="option"
                aria-selected={selected}
                aria-disabled={row.disabled ? true : undefined}
                tabIndex={row.disabled ? -1 : 0}
                onClick={() => {
                  if (!row.disabled) {
                    onChoose(row.id);
                  }
                }}
                onKeyDown={(event) => onKeyDown(event, row)}
                className={cn(
                  "flex items-baseline gap-2 px-3 py-1.5 text-sm outline-none [&+&]:border-t focus-visible:ring-2 focus-visible:ring-ring/50 focus-visible:ring-inset",
                  row.disabled ? "cursor-not-allowed text-muted-foreground" : "cursor-pointer hover:bg-muted",
                  selected && "bg-primary-subtle font-semibold text-primary-subtle-foreground hover:bg-primary-subtle",
                )}
              >
                <span className="font-medium">{row.symbol}</span>{" "}
                <span className="min-w-0 flex-1 truncate">{row.name}</span>{" "}
                <span className={cn("shrink-0 text-xs", !selected && "text-muted-foreground")}>{row.note}</span>
              </div>
            );
          })}
        </div>
      )}
      {more > 0 ? <p className="text-xs text-muted-foreground">{`${more} more. Type more of the symbol or the name.`}</p> : null}
    </Field>
  );
}
