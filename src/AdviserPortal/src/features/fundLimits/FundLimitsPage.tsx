import { Link, useSearchParams } from "react-router";
import { CheckField, Muted, Page, PageHeading, recordLinkClass, StatusBadge } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { noTaxSettings, notCheckedYet, noUnit } from "@/features/fundLimits/fundLimitText";
import { fundStatusTone, waitsClass } from "@/features/managedFunds/fundText";
import { type ManagedFund, useGetManagedFundsQuery } from "@/features/managedFunds/managedFundsApi";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";

/** What the firm states of the fund, in two days, neither of which breaks at a hyphen. The platform says of no fund that it is one. */
function StatedDays({ fund: { multiRatePieFrom, multiRatePieTo } }: { fund: ManagedFund }) {
  if (multiRatePieFrom === null) {
    return <>{noTaxSettings}</>;
  }
  return (
    <>
      <span className="whitespace-nowrap">{`From ${multiRatePieFrom}`}</span>
      {multiRatePieTo === null ? null : <>{" "}<span className="whitespace-nowrap">{`through ${multiRatePieTo}`}</span></>}
    </>
  );
}

function FundRow({ fund }: { fund: ManagedFund }) {
  const limits = `/managed-funds/${fund.id}/limits`;
  return (
    <TableRow>
      <TableCell className="min-w-40 whitespace-normal">
        <Link to={limits} className={recordLinkClass}>{fund.name}</Link>
      </TableCell>
      <TableCell>
        <StatusBadge status={fund.status} tone={fundStatusTone(fund.status)} />
      </TableCell>
      <TableCell>{fund.unit === null ? noUnit : (fund.limitsCheckedThrough ?? notCheckedYet)}</TableCell>
      <TableCell numeric>{fund.openLimitBreaches}</TableCell>
      <TableCell numeric>
        {fund.unassessedLimitBreaches > 0 ? (
          <Link to={`${limits}?assessed=false`} className={cn(recordLinkClass, waitsClass)}>{fund.unassessedLimitBreaches}</Link>
        ) : (
          fund.unassessedLimitBreaches
        )}
      </TableCell>
      <TableCell className="whitespace-normal"><StatedDays fund={fund} /></TableCell>
    </TableRow>
  );
}

/** adviser-portal-fund-limits "The nav item and the landing page" (FL3): the funds of the firm and the state of their limits. */
export function FundLimitsPage() {
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  const withClosed = params.get("closed") === "1";
  const { data, isError } = useGetManagedFundsQuery({ enabledOnly: !withClosed, page, pageSize: 20 });

  function goTo(next: number, closed: boolean) {
    setParams({ ...(closed ? { closed: "1" } : {}), page: String(next) });
  }

  return (
    <Page>
      <PageHeading title="Fund limits" />
      <Muted>Every date on this page is a UTC date.</Muted>
      <Muted>The platform checks the limits of a fund for each day, two days after it at the earliest. A breach stops nothing.</Muted>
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
                  <TableHead>Status</TableHead>
                  <TableHead>Checked through</TableHead>
                  <TableHead numeric>Open breaches</TableHead>
                  <TableHead numeric>Not assessed</TableHead>
                  <TableHead>Stated as a multi-rate PIE</TableHead>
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
