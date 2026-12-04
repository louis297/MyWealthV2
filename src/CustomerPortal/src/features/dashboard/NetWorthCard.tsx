import { KeyFigure, KeyFigureNote } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import type { NetWorth } from "@/features/dashboard/dashboardApi";
import { notConvertedReason } from "@/features/dashboard/fold";
import { formatMoney } from "@/shared/format/money";

/**
 * customer-portal-look C76: the first part of the Dashboard. The total of now in the reporting currency, with a note
 * on the rates when a rate was used, and the currencies it leaves out.
 */
export function NetWorthCard({ netWorth }: { netWorth: NetWorth }) {
  const folded = netWorth.folded;
  const reporting = folded.currency;
  const empty = netWorth.currencies.length === 0;
  const onlyReporting = netWorth.currencies.every((row) => row.currency === reporting);
  const left = folded.currencies.filter((line) => line.status !== "Folded");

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
      </CardContent>
    </Card>
  );
}
