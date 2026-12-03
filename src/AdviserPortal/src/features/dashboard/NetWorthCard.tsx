import { KeyFigure, KeyFigureNote } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import type { NetWorth } from "@/features/dashboard/dashboardApi";
import { notFoldedReason } from "@/features/dashboard/valuationText";
import { formatMoney } from "@/shared/format/money";

/**
 * adviser-portal-dashboard-work-first WF2–WF4: the net worth of now in the reporting currency, as the server folded
 * it, with the currencies the total leaves out. It names no date: net worth now uses the latest price of any age.
 */
export function NetWorthCard({ data, className }: { data: NetWorth; className?: string }) {
  const currencies = useGetCurrenciesQuery();
  const { folded } = data;
  const places = currencies.data?.find((currency) => currency.code === folded.currency)?.decimalPlaces;
  const count = data.currencies.length;
  const left = folded.currencies
    .filter((line) => line.status !== "Folded")
    .sort((a, b) => a.currency.localeCompare(b.currency));

  return (
    <Card className={className}>
      <CardContent>
        <KeyFigure label="Total net worth" value={formatMoney(folded.total, folded.currency, places)}>
          <KeyFigureNote>{basis(data)}</KeyFigureNote>
          {folded.complete || left.length === 0 ? null : (
            <KeyFigureNote warning>
              {`Not counted: ${left.map((line) => `${line.currency} (${notFoldedReason(line)})`).join(", ")}`}
            </KeyFigureNote>
          )}
        </KeyFigure>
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
