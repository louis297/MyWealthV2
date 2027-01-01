import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useAccountPage } from "@/features/accounts/AccountDetailPage";
import { isCustodial } from "@/features/accounts/custodyRules";
import { AccountFundTaxSummaries } from "@/features/fundTax/AccountFundTaxSummaries";
import { type AccountFundTaxLine, useGetAccountFundTaxLinesQuery } from "@/features/fundTax/fundTaxApi";
import { TaxLineRows } from "@/features/fundTax/FundTaxLineWorking";
import { amountsIn, daysOf, quarterName } from "@/features/fundTax/fundTaxText";
import { useListParams } from "@/features/managedFunds/useListParams";
import { canReadManagedFunds } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";

function LinesTable({ lines }: { lines: AccountFundTaxLine[] }) {
  // An Adviser opens no page under /managed-funds (fund-tax R1).
  const opensFunds = canReadManagedFunds(useAppSelector((state) => state.session.currentUser?.role));
  const under = "block text-xs text-muted-foreground";
  return (
    <Card className="gap-0 py-0">
      <CardContent className="@container px-0">
        <Table aria-label="Tax lines">
          <TableHeader>
            <TableRow>
              <TableHead>Quarter</TableHead>
              <TableHead>Fund</TableHead>
              <TableHead numeric>Attributed</TableHead>
              <TableHead>Rate</TableHead>
              <TableHead numeric>Tax</TableHead>
              <TableHead numeric>Net tax</TableHead>
              <TableHead>Outcome</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line) => (
              <TaxLineRows
                key={line.id}
                line={line}
                lead={
                  <>
                    <TableCell>
                      {quarterName(line)}
                      <span className={under}>{daysOf(line)}</span>
                    </TableCell>
                    <TableCell className="whitespace-normal">
                      {opensFunds ? (
                        <Link to={`/managed-funds/${line.managedFundId}/tax/quarters?taxYear=${line.taxYear}`} className={recordLinkClass}>
                          {line.managedFundName}
                        </Link>
                      ) : <span>{line.managedFundName}</span>}
                      <span className={under}>{line.symbol}</span>
                    </TableCell>
                  </>
                }
              />
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function TaxLines({ accountId, currency }: { accountId: string; currency: string }) {
  const { page, goTo } = useListParams();
  const { data, isError } = useGetAccountFundTaxLinesQuery({ accountId, page, pageSize: 20 });
  return (
    <Section title="Tax of managed funds">
      <Muted>
        For each quarter in which this account was attributed income of a managed fund, the fund worked out tax at the investor rate of the
        customer. It took the tax by cancelling units, or gave a credit by issuing units. A quarter is listed once it is applied.
      </Muted>
      {!data ? (
        <Muted>{isError ? "The tax lines could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>No managed fund has worked out tax for this account.</Muted>
      ) : (
        <>
          <Muted>{amountsIn(currency)}</Muted>
          <LinesTable lines={data.items} />
          <Muted>The rate is the one the fund used when the quarter was worked out. A notice recorded later does not change it.</Muted>
        </>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </Section>
  );
}

/** adviser-portal-fund-tax "The tax lines of an Account" (FT31), a page under the tab Holdings of the account, with its tax years over
 * them (adviser-portal-fund-tax-statements TS31). */
export function AccountFundTaxPage() {
  const { account } = useAccountPage();
  return isCustodial(account) && account.customerId !== null ? (
    <div className="flex flex-col gap-6">
      <AccountFundTaxSummaries accountId={account.id} customerId={account.customerId} />
      <TaxLines accountId={account.id} currency={account.currency} />
    </div>
  ) : (
    <Muted>This page is for the account of a customer.</Muted>
  );
}
