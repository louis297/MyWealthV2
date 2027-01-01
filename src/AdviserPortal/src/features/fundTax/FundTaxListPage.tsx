import { Link, useSearchParams } from "react-router";
import { CheckField, Muted, Page, PageHeading, recordLinkClass, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isIncomeBehind, notAttributedYet, noTaxSettings, notValuedYet, notWorkedOutYet } from "@/features/fundTax/fundTaxText";
import { fundStatusTone, waitsClass } from "@/features/managedFunds/fundText";
import { type ManagedFund, useGetManagedFundsQuery } from "@/features/managedFunds/managedFundsApi";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";

function FundRow({ fund }: { fund: ManagedFund }) {
  return (
    <TableRow>
      <TableCell>
        <Link to={`/managed-funds/${fund.id}/tax`} className={recordLinkClass}>{fund.name}</Link>
        {fund.multiRatePieTo === null ? null : (
          <span className="block text-xs text-muted-foreground">{`Last PIE day ${fund.multiRatePieTo}.`}</span>
        )}
        {isIncomeBehind(fund) ? (
          <span className={cn("block text-xs", waitsClass)}>The income of this fund is behind its valuation.</span>
        ) : null}
      </TableCell>
      <TableCell>{fund.baseCurrency}</TableCell>
      <TableCell>
        <StatusBadge status={fund.status} tone={fundStatusTone(fund.status)} />
      </TableCell>
      <TableCell>{fund.multiRatePieFrom ?? noTaxSettings}</TableCell>
      <TableCell>{fund.multiRatePieFrom === null ? null : (fund.incomeThrough ?? notWorkedOutYet)}</TableCell>
      <TableCell>{fund.valuedThrough ?? notValuedYet}</TableCell>
      <TableCell>{fund.multiRatePieFrom === null ? null : (fund.attributedThrough ?? notAttributedYet)}</TableCell>
      <TableCell numeric>
        {fund.multiRatePieFrom === null ? null : (
          <Link
            to={`/managed-funds/${fund.id}/tax/quarters?open=true`}
            className={cn(recordLinkClass, fund.openFundTaxQuarters > 0 ? waitsClass : null)}
          >
            {fund.openFundTaxQuarters}
          </Link>
        )}
      </TableCell>
    </TableRow>
  );
}

/** adviser-portal-fund-income "The page Fund tax" (FI4, FI5) and adviser-portal-fund-tax FT23: the funds of the firm and the state of
 * their tax. */
export function FundTaxListPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  const withClosed = params.get("closed") === "1";
  const { data, isError } = useGetManagedFundsQuery({ enabledOnly: !withClosed, page, pageSize: 20 });

  function goTo(next: number, closed: boolean) {
    setParams({ ...(closed ? { closed: "1" } : {}), page: String(next) });
  }

  return (
    <Page>
      <PageHeading title="Fund tax" />
      <Muted>Every date on this page is a UTC date.</Muted>
      <CheckField checked={withClosed} onChange={(event) => goTo(1, event.target.checked)}>
        Show closed funds
      </CheckField>
      {!data ? (
        <Muted>{isError ? "The funds could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>Your firm has no managed fund.</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Funds">
              <TableHeader>
                <TableRow>
                  <TableHead>Fund</TableHead>
                  <TableHead className="whitespace-normal">Base currency</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead className="whitespace-normal">Tax settings from</TableHead>
                  <TableHead className="whitespace-normal">Income worked out through</TableHead>
                  <TableHead className="whitespace-normal">Valued through</TableHead>
                  <TableHead className="whitespace-normal">Attributed through</TableHead>
                  <TableHead numeric className="whitespace-normal">Open quarters</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((fund) => <FundRow key={fund.id} fund={fund} />)}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={(next) => goTo(next, withClosed)} />
    </Page>
  );
}
