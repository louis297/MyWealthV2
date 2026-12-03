/**
 * adviser-portal-visual-language "Type and measures": a share as the filled part of a fixed track. It is hidden from
 * a screen reader, and a bar is never the only sign of size: the percentage and the value stand beside it.
 */
export function ShareBar({ fraction }: { fraction: number }) {
  const share = Math.min(Math.max(fraction, 0), 1);
  return (
    <span
      aria-hidden="true"
      data-slot="share-bar"
      className="inline-block h-1.5 w-16 shrink-0 overflow-hidden rounded-full bg-muted align-middle"
    >
      {share > 0 ? (
        <span
          data-slot="share-bar-fill"
          className="block h-full min-w-0.5 rounded-full bg-primary"
          style={{ width: `${Math.round(share * 10000) / 100}%` }}
        />
      ) : null}
    </span>
  );
}
