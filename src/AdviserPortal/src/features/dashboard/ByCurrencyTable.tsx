import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import type { NetWorth } from "@/features/dashboard/dashboardApi";
import { formatAmount } from "@/shared/format/money";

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
            {data.currencies.map((row) => {
              const line = folded.currencies.find((other) => other.currency === row.currency);
              const own = places(row.currency);
              return (
                <TableRow key={row.currency}>
                  <TableHead scope="row">{row.currency}</TableHead>
                  <TableCell numeric>{formatAmount(row.assets.cash, own)}</TableCell>
                  <TableCell numeric>{formatAmount(row.assets.holdings, own)}</TableCell>
                  {liabilities ? <TableCell numeric>{formatAmount(row.liabilities.total, own)}</TableCell> : null}
                  <TableCell numeric>{formatAmount(row.net, own)}</TableCell>
                  <TableCell numeric>
                    {line?.value == null ? null : formatAmount(line.value, places(folded.currency))}
                  </TableCell>
                  <TableCell numeric />
                </TableRow>
              );
            })}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}
