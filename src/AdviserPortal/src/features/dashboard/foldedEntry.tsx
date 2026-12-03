import type { FoldedTotal } from "@/features/dashboard/dashboardApi";
import { formatMoney } from "@/shared/format/money";

/** The decimal places of a currency, once the currencies have answered. */
export type Places = (code: string) => number | undefined;

/*
 * adviser-portal-dashboard-net-worth-parts "One value for several currencies": the rules of an entry (a line of the
 * net worth card, a customer, an account type). The value is the entry's own `folded.total`; the page adds nothing up.
 */

/** Whether at least one line of the entry is folded, so that it has a value. */
export function hasFolded(fold: FoldedTotal): boolean {
  return fold.currencies.some((line) => line.status === "Folded");
}

/** The currencies whose line is not folded, by code. */
export function notCounted(fold: FoldedTotal): string[] {
  return fold.currencies
    .filter((line) => line.status !== "Folded")
    .map((line) => line.currency)
    .sort((a, b) => a.localeCompare(b));
}

/**
 * The amounts of the entry, one per line in the order sent (by code). None when the only line is in the reporting
 * currency: it would repeat the value (NP8).
 */
export function entryAmounts(fold: FoldedTotal, places: Places): string[] {
  if (fold.currencies.length === 1 && fold.currencies[0].currency === fold.currency) {
    return [];
  }
  return fold.currencies.map((line) => formatMoney(line.total, line.currency, places(line.currency)));
}

/** NP10: the entries with a folded line by value, the largest first, then the tie-break; after them the others. */
export function orderEntries<T>(entries: T[], fold: (entry: T) => FoldedTotal, tieBreak: (a: T, b: T) => number): T[] {
  const withValue = entries.filter((entry) => hasFolded(fold(entry)));
  const without = entries.filter((entry) => !hasFolded(fold(entry)));
  return [
    ...withValue.sort((a, b) => fold(b).total - fold(a).total || tieBreak(a, b)),
    ...without.sort(tieBreak),
  ];
}

/** A line of 12 px with parts joined by " · "; a part does not wrap, the line wraps between parts. */
export function PartsLine({ parts }: { parts: string[] }) {
  if (parts.length === 0) {
    return null;
  }
  return (
    <p className="text-xs text-muted-foreground">
      {parts.map((part, index) => (
        <span key={part}>
          {index === 0 ? null : " · "}
          <span className="whitespace-nowrap">{part}</span>
        </span>
      ))}
    </p>
  );
}

/**
 * NP9: the value of the entry, with "Not counting <currencies>" under it when some line is not folded, or "Not
 * converted" in its place when none is.
 */
export function EntryValue({
  fold,
  value,
  valueClassName,
  share,
}: {
  fold: FoldedTotal;
  value: string;
  /** The value as an element of its own with these classes; as plain text in its cell without. */
  valueClassName?: string;
  /** The share under the value, where the part shows one. */
  share?: string | null;
}) {
  if (!hasFolded(fold)) {
    return <span className="text-status-attention-foreground">Not converted</span>;
  }
  const left = notCounted(fold);
  return (
    <>
      {valueClassName ? <p className={valueClassName}>{value}</p> : value}
      {share ? <p className="text-xs text-muted-foreground">{share}</p> : null}
      {left.length === 0 ? null : (
        <p className="text-xs text-status-attention-foreground">{`Not counting ${left.join(", ")}`}</p>
      )}
    </>
  );
}
