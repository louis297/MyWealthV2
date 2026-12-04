import { type KeyboardEvent } from "react";
import { Field, FieldLabel } from "@/components/ui/field";
import { Input } from "@/components/ui/input";

/** A row of the list: what it is named, and the words after the name. */
export type NameSearchRow = { id: string; name: string; parts: string[] };

/**
 * names-not-ids "The filters of the Transactions list": a field whose text is searched on the server, with the rows
 * found in a `listbox` under it, drawn as the Instrument field of Place order. The list is shown while `rows` is set;
 * a press on a row, or Enter on it, chooses it. The page owns the text, the search and the choice.
 */
export function NameSearchField({
  id,
  label,
  text,
  onTextChange,
  rows,
  onChoose,
}: {
  id: string;
  label: string;
  text: string;
  onTextChange: (text: string) => void;
  rows: NameSearchRow[] | null;
  onChoose: (row: NameSearchRow) => void;
}) {
  function onKeyDown(event: KeyboardEvent<HTMLDivElement>, row: NameSearchRow) {
    if (event.key === "Enter" || event.key === " ") {
      event.preventDefault();
      onChoose(row);
    }
  }

  return (
    <Field width="long" className="relative">
      <FieldLabel htmlFor={id}>{label}</FieldLabel>
      <Input id={id} autoComplete="off" value={text} onChange={(event) => onTextChange(event.target.value)} />
      {rows ? (
        <div
          role="listbox"
          aria-label={label}
          data-control
          className="absolute top-full right-0 left-0 z-10 mt-1 flex flex-col overflow-hidden rounded-md border bg-popover text-popover-foreground shadow-md"
        >
          {rows.length === 0 ? (
            <p className="px-3 py-1.5 text-sm text-muted-foreground">Nothing found.</p>
          ) : (
            rows.map((row) => (
              <div
                key={row.id}
                role="option"
                aria-selected={false}
                tabIndex={0}
                onClick={() => onChoose(row)}
                onKeyDown={(event) => onKeyDown(event, row)}
                className="flex cursor-pointer items-baseline gap-2 px-3 py-1.5 text-sm outline-none hover:bg-muted focus-visible:ring-2 focus-visible:ring-ring/50 focus-visible:ring-inset [&+&]:border-t"
              >
                <span className="font-medium">{row.name}</span>
                {row.parts.map((part) => (
                  <span key={part} className="shrink-0 text-xs text-muted-foreground">
                    {part}
                  </span>
                ))}
              </div>
            ))
          )}
        </div>
      ) : null}
    </Field>
  );
}
