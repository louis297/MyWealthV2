import { cn } from "cn";
import { KeyFigure, KeyFigureNote } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { custodyLabel, externalNote } from "@/features/accounts/custodyLabel";
import type { FoldedTotal, NetWorth } from "@/features/dashboard/dashboardApi";
import { entryAmounts, isConverted, notConvertedReason, notCounting, unbrokenMoney } from "@/features/dashboard/fold";
import { PartsBar } from "@/shared/components/PartsBar";
import { formatMoney } from "@/shared/format/money";
import { formatShare, shareFraction } from "@/shared/format/share";

/** The two parts, always in this order (customer-portal-look, "The two parts"). */
const modes = [
  { mode: "Custodial", mark: "bg-primary" },
  { mode: "External", mark: "bg-chart-2" },
] as const;

/**
 * customer-portal-look C76, C77: the first part of the Dashboard. The total of now in the reporting currency, with a
 * note on the rates when a rate was used and the currencies it leaves out; beside it the two parts, held on platform
 * and held elsewhere, each with its value, its share and its amounts.
 */
export function NetWorthCard({ netWorth }: { netWorth: NetWorth }) {
  const folded = netWorth.folded;
  const reporting = folded.currency;
  const empty = netWorth.currencies.length === 0;
  const onlyReporting = netWorth.currencies.every((row) => row.currency === reporting);
  const left = folded.currencies.filter((line) => line.status !== "Folded");
  const lines = modes.flatMap(({ mode, mark }) => {
    const entry = netWorth.breakdowns.byCustodyMode.find((item) => item.custodyMode === mode);
    return entry ? [{ mode, mark, folded: entry.folded }] : [];
  });
  const shareOf = (entry: FoldedTotal) => (isConverted(entry) ? formatShare(entry.total, folded.total) : null);
  const withShare = lines.filter((line) => shareOf(line.folded) !== null);
  const fraction = (mode: string) => {
    const line = lines.find((item) => item.mode === mode);
    return line ? shareFraction(line.folded.total, folded.total) : null;
  };

  return (
    <Card>
      <CardContent className="grid gap-6 lg:grid-cols-2 lg:gap-10">
        <KeyFigure label="Your net worth" value={formatMoney(folded.total, reporting)}>
          {empty ? <KeyFigureNote>No balances.</KeyFigureNote> : null}
          {!empty && !onlyReporting ? (
            <KeyFigureNote>{`In ${reporting}, at today's exchange rates.`}</KeyFigureNote>
          ) : null}
          {left.length > 0 ? (
            <KeyFigureNote warning>
              {`Not counted: ${left.map((line) => `${line.currency} (${notConvertedReason(line.status)})`).join(", ")}`}
            </KeyFigureNote>
          ) : null}
        </KeyFigure>
        {lines.length === 0 ? null : (
          <div className="flex flex-col justify-center gap-4">
            {withShare.length === 2 ? <PartsBar first={fraction("Custodial")} second={fraction("External")} /> : null}
            {lines.map((line) => {
              const amounts = entryAmounts(line.folded);
              const share = shareOf(line.folded);
              const leftOut = notCounting(line.folded);
              return (
                <div key={line.mode} data-slot="net-worth-part" className="flex items-start justify-between gap-4">
                  <div className="flex min-w-0 gap-2.5">
                    <span aria-hidden="true" className={cn("mt-1.5 size-2.5 shrink-0 rounded-[3px]", line.mark)} />
                    <div className="flex min-w-0 flex-col gap-0.5">
                      <p className="text-sm font-medium">{custodyLabel(line.mode)}</p>
                      {amounts ? <p className="text-xs text-muted-foreground">{amounts}</p> : null}
                      {line.mode === "External" ? <p className="text-xs text-muted-foreground">{externalNote}</p> : null}
                    </div>
                  </div>
                  <div className="flex shrink-0 flex-col items-end gap-0.5 text-right">
                    {isConverted(line.folded) ? (
                      <p className="text-sm font-semibold whitespace-nowrap tabular-nums">
                        {unbrokenMoney(line.folded.total, reporting)}
                      </p>
                    ) : (
                      <p className="text-sm text-status-attention-foreground">Not converted</p>
                    )}
                    {share ? <p className="text-xs text-muted-foreground tabular-nums">{share}</p> : null}
                    {leftOut ? <p className="text-xs text-status-attention-foreground">{leftOut}</p> : null}
                  </div>
                </div>
              );
            })}
          </div>
        )}
      </CardContent>
    </Card>
  );
}
