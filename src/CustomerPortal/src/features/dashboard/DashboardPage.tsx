import { useAppSelector } from "@/app/hooks";
import { Muted, Page, PageHeading, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { ByCurrency } from "@/features/dashboard/ByCurrency";
import { useGetCustomerNetWorthQuery } from "@/features/dashboard/dashboardApi";
import { HeldOnPlatformChart } from "@/features/dashboard/HeldOnPlatformChart";
import { NetWorthCard } from "@/features/dashboard/NetWorthCard";

export function DashboardPage() {
  const id = useAppSelector((state) => state.session.currentUser?.id);
  const { data, isLoading, isError } = useGetCustomerNetWorthQuery(id ?? "", { skip: !id });

  if (!id || isLoading) {
    return <Muted>Loading session…</Muted>;
  }

  if (isError || !data) {
    return <Muted>Net worth is not available.</Muted>;
  }

  return (
    <Page>
      <PageHeading title="Dashboard" />
      <NetWorthCard netWorth={data} />
      <HeldOnPlatformChart />
      <div className="grid gap-7 lg:grid-cols-2 [&>*]:min-w-0">
        <ByCurrency netWorth={data} />
        <Section title="Top holdings">
          {data.breakdowns.topHoldings.length === 0 ? <Muted>No balances.</Muted> : (
            <Card className="gap-0 py-0">
              <CardContent className="px-0">
                <Table>
                  <TableHeader>
                    <TableRow>
                      <TableHead>Symbol</TableHead>
                      <TableHead>Market value</TableHead>
                    </TableRow>
                  </TableHeader>
                  <TableBody>
                    {data.breakdowns.topHoldings.map((holding) => (
                      <TableRow key={holding.instrumentId}>
                        <TableCell>{holding.symbol}</TableCell>
                        <TableCell>{holding.marketValue} {holding.currency}</TableCell>
                      </TableRow>
                    ))}
                  </TableBody>
                </Table>
              </CardContent>
            </Card>
          )}
        </Section>
      </div>
      <Section title="By account type">
        {data.breakdowns.byAccountType.length === 0 ? <Muted>No balances.</Muted> : (
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead>Type</TableHead>
                    <TableHead>Net</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.breakdowns.byAccountType.map((row) => (
                    <TableRow key={row.type}>
                      <TableCell>{row.type}</TableCell>
                      <TableCell>
                        {row.currencies.map((currency) => `${currency.currency} ${currency.net}`).join(", ")}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
        )}
      </Section>
    </Page>
  );
}
