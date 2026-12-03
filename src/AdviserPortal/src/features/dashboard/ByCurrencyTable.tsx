import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import type { FoldLine, NetWorth, NetWorthCurrency } from "@/features/dashboard/dashboardApi";
import { ShareBar } from "@/shared/components/ShareBar";
import { formatAmount } from "@/shared/format/money";
import { formatShare, shareFraction } from "@/shared/format/share";

type CurrencyRow = { row: NetWorthCurrency; line?: FoldLine; value: number | null };

/**
 * WF10, WF11: the folded currencies by their value in the reporting currency, the largest first, then by code; after
 * them the currencies that are not folded, by code. The server sends them by code.
 */
export function orderByValue(data: NetWorth): CurrencyRow[] {
  const rows = data.currencies.map((row) => {
    const line = data.folded.currencies.find((other) => other.currency === row.currency);
    return { row, line, value: line?.status === "Folded" ? line.value : null };
  });
  const byCode = (a: CurrencyRow, b: CurrencyRow) => a.row.currency.localeCompare(b.row.currency);
  return [
    ...rows.filter((entry) => entry.value !== null).sort((a, b) => b.value! - a.value! || byCode(a, b)),
    ...rows.filter((entry) => entry.value === null).sort(byCode),
  ];
}

/**
 * adviser-portal-dashboard-work-first "By currency" (WF9–WF13, D2): the totals per currency, each with its value in
 * the reporting currency as the server folded it. The page works out no value itself.
 */
export function ByCurrencyTable({ data }: { data: NetWorth }) {
  const currencies = useGetCurrenciesQuery();
  const { folded } = data;
  const places = (code: string) => currencies.data?.find((currency) => currency.code === code)?.decimalPlaces;
  // Liabilities are empty until an account type has one; the column would be 0 in every row.
  const liabilities = data.currencies.some((row) => row.liabilities.total !== 0);

  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="By currency">
          <TableHeader>
            <TableRow>
              <TableHead>Currency</TableHead>
              <TableHead numeric>Cash</TableHead>
              <TableHead numeric>Holdings</TableHead>
              {liabilities ? <TableHead numeric>Liabilities</TableHead> : null}
              <TableHead numeric>Net</TableHead>
              <TableHead numeric>{`In ${folded.currency}`}</TableHead>
              <TableHead numeric>Share of net worth</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {orderByValue(data).map(({ row, value }) => {
              const own = places(row.currency);
              const share = value === null ? null : formatShare(value, folded.total);
              return (
                <TableRow key={row.currency}>
                  <TableHead scope="row">{row.currency}</TableHead>
                  <TableCell numeric>{formatAmount(row.assets.cash, own)}</TableCell>
                  <TableCell numeric>{formatAmount(row.assets.holdings, own)}</TableCell>
                  {liabilities ? <TableCell numeric>{formatAmount(row.liabilities.total, own)}</TableCell> : null}
                  <TableCell numeric>{formatAmount(row.net, own)}</TableCell>
                  <TableCell numeric>{value === null ? null : formatAmount(value, places(folded.currency))}</TableCell>
                  <TableCell numeric>
                    {value === null || share === null ? null : (
                      <span className="inline-flex items-center gap-2">
                        <ShareBar fraction={shareFraction(value, folded.total)} />
                        <span className="min-w-12">{share}</span>
                      </span>
                    )}
                  </TableCell>
                </TableRow>
              );
            })}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}
