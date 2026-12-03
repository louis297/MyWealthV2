/**
 * adviser-portal-dashboard-net-worth-parts "The parts bar" (NP5): the two parts of a whole, side by side, each as wide
 * as its share. Funds under management is the first part, in `primary`; External assets the second, in `chart-2`. It
 * is hidden from a screen reader: the share of each part is text beside it, and a bar is never the only sign of size.
 */
export function PartsBar({ first, second }: { first: number | null; second: number | null }) {
  const parts = [
    { key: "first", fraction: first, tone: "bg-primary" },
    { key: "second", fraction: second, tone: "bg-chart-2" },
  ].filter((part): part is { key: string; fraction: number; tone: string } => part.fraction !== null && part.fraction > 0);
  if (parts.length === 0) {
    return null;
  }

  return (
    <div aria-hidden="true" data-slot="parts-bar" className="flex h-2 w-full gap-0.5 overflow-hidden rounded-[4px]">
      {parts.map((part) => (
        <span
          key={part.key}
          data-slot="parts-bar-part"
          className={`block h-full min-w-0.5 ${part.tone}`}
          style={{ width: `${Math.round(Math.min(part.fraction, 1) * 1000) / 10}%` }}
        />
      ))}
    </div>
  );
}
