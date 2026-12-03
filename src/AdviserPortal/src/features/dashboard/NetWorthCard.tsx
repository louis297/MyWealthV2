import { KeyFigure, KeyFigureNote } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import type { FoldedTotal, NetWorth } from "@/features/dashboard/dashboardApi";
import { entryAmounts, EntryValue, hasFolded, PartsLine, type Places } from "@/features/dashboard/foldedEntry";
import { notFoldedReason } from "@/features/dashboard/valuationText";
import { PartsBar } from "@/shared/components/PartsBar";
import { formatMoney } from "@/shared/format/money";
import { formatShare, shareFraction } from "@/shared/format/share";

/** adviser-portal-dashboard-net-worth-parts "The net worth card in two parts": the two lines, always in this order. */
const custodyParts = [
  { custodyMode: "Custodial", label: "Funds under management", words: "Custodial accounts", mark: "bg-primary" },
  { custodyMode: "External", label: "External assets", words: "External accounts", mark: "bg-chart-2" },
] as const;

/**
 * adviser-portal-dashboard-work-first WF2–WF4: the net worth of now in the reporting currency, as the server folded
 * it, with the currencies the total leaves out. It names no date: net worth now uses the latest price of any age.
 * Under it (net worth parts NP2–NP6) the parts bar and the two lines of funds under management and External assets,
 * each the folded total of its entry of `byCustodyMode`. The card adds nothing up.
 */
export function NetWorthCard({ data, className }: { data: NetWorth; className?: string }) {
  const currencies = useGetCurrenciesQuery();
  const { folded } = data;
  const places: Places = (code) => currencies.data?.find((currency) => currency.code === code)?.decimalPlaces;
  const count = data.currencies.length;
  const left = folded.currencies
    .filter((line) => line.status !== "Folded")
    .sort((a, b) => a.currency.localeCompare(b.currency));
  const entries = data.breakdowns.byCustodyMode;
  // NP4: no part has a share of a total of 0 or below, nor an entry with nothing folded.
  const shareOf = (fold?: FoldedTotal) => (fold && hasFolded(fold) && folded.total > 0 ? fold.total : null);
  const lines = custodyParts.map((part) => {
    const fold = entries.find((entry) => entry.custodyMode === part.custodyMode)?.folded;
    return { ...part, fold, share: shareOf(fold) };
  });

  return (
    <Card className={className}>
      <CardContent className="flex flex-col gap-4">
        <KeyFigure label="Total net worth" value={formatMoney(folded.total, folded.currency, places(folded.currency))}>
          <KeyFigureNote>{basis(data)}</KeyFigureNote>
          {folded.complete || left.length === 0 ? null : (
            <KeyFigureNote warning>
              {`Not counted: ${left.map((line) => `${line.currency} (${notFoldedReason(line)})`).join(", ")}`}
            </KeyFigureNote>
          )}
        </KeyFigure>
        {entries.length === 0 ? null : (
          <div className="flex flex-col gap-3">
            <PartsBar
              first={lines[0].share === null ? null : shareFraction(lines[0].share, folded.total)}
              second={lines[1].share === null ? null : shareFraction(lines[1].share, folded.total)}
            />
            {lines.map((line) => (
              <div key={line.custodyMode} data-slot="net-worth-part" className="flex items-start gap-2">
                <span aria-hidden="true" data-slot="net-worth-part-mark" className={`mt-1 size-2 shrink-0 rounded-[2px] ${line.mark}`} />
                <div className="min-w-0 flex-1">
                  <p className="text-data font-medium">{line.label}</p>
                  <PartsLine parts={[line.words, ...(line.fold ? entryAmounts(line.fold, places) : [])]} />
                </div>
                <div className="text-right">
                  {line.fold ? (
                    <EntryValue
                      fold={line.fold}
                      value={formatMoney(line.fold.total, folded.currency, places(folded.currency))}
                      valueClassName="text-data font-semibold tabular-nums whitespace-nowrap"
                      share={line.share === null ? null : formatShare(line.share, folded.total)}
                    />
                  ) : (
                    // NP4, D25: a custody mode with no Open account in scope keeps its line.
                    <p className="text-data text-muted-foreground">None</p>
                  )}
                </div>
              </div>
            ))}
          </div>
        )}
      </CardContent>
    </Card>
  );

  function basis({ currencies: held, folded: fold }: NetWorth) {
    if (count === 0) {
      return "No balances.";
    }
    // Nothing is folded when the only currency is the reporting currency, so no rate was used.
    if (count === 1 && held[0].currency === fold.currency) {
      return `${fold.currency} only`;
    }
    return `In ${fold.currency} at today's exchange rates · ${count} ${count === 1 ? "currency" : "currencies"}`;
  }
}
