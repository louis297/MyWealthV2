import { Link, useSearchParams } from "react-router";
import { CheckField, CustodyTag, FilterBar, Muted, Page, PageHeading, recordLinkClass, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAccountsQuery } from "@/features/accounts/accountsApi";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { formatAmount, formatMoney } from "@/shared/format/money";
import { Pager } from "@/shared/components/Pager";

export function AccountsListPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  // adviser-portal-advisory-fees FA29: kept in the address as unpaidFee=1.
  const unpaidOnly = params.get("unpaidFee") === "1";
  const { data } = useGetAccountsQuery({ page, hasUnpaidAdvisoryFee: unpaidOnly || undefined });
  const currencies = useGetCurrenciesQuery();
  const places = (code: string) => currencies.data?.find((item) => item.code === code)?.decimalPlaces;

  function updateParam(key: string, value: string | null) {
    const updated = new URLSearchParams(params);
    if (value) {
      updated.set(key, value);
    } else {
      updated.delete(key);
    }
    if (key !== "page") {
      updated.set("page", "1");
    }
    setParams(updated);
  }

  return (
    <Page>
      <PageHeading title="Accounts" />
      <FilterBar>
        <CheckField checked={unpaidOnly} onChange={(event) => updateParam("unpaidFee", event.target.checked ? "1" : null)}>
          Unpaid advisory fee
        </CheckField>
      </FilterBar>
      {unpaidOnly && data && data.items.length === 0 ? <Muted>No account has an unpaid advisory fee.</Muted> : null}
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>Account</TableHead>
                <TableHead>Customer</TableHead>
                <TableHead>Type</TableHead>
                <TableHead>Custody</TableHead>
                <TableHead>Currency</TableHead>
                <TableHead numeric>Cash balance</TableHead>
                <TableHead>Status</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {(data?.items ?? []).map((item) => (
                <TableRow key={item.id}>
                  <TableCell>
                    <Link to={`/accounts/${item.id}`} className={recordLinkClass}>
                      {item.name}
                    </Link>
                  </TableCell>
                  <TableCell>
                    <Link to={`/customers/${item.customerId}`} className={recordLinkClass}>
                      {item.customerName}
                    </Link>
                  </TableCell>
                  <TableCell>{item.type}</TableCell>
                  <TableCell>
                    <CustodyTag custodyMode={item.custodyMode} />
                  </TableCell>
                  <TableCell>{item.currency}</TableCell>
                  <TableCell numeric>
                    {formatAmount(item.cashBalance, places(item.currency))}
                    {(item.unpaidAdvisoryFee ?? 0) > 0 ? (
                      <p className="text-muted-foreground text-xs">
                        {`Fee unpaid ${formatMoney(item.unpaidAdvisoryFee ?? 0, item.currency, places(item.currency))}`}
                      </p>
                    ) : null}
                  </TableCell>
                  <TableCell>
                    <StatusBadge status={item.status} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Pager
        page={page}
        pageSize={20}
        totalCount={data?.totalCount ?? 0}
        onPage={(next) => updateParam("page", String(next))}
      />
    </Page>
  );
}
