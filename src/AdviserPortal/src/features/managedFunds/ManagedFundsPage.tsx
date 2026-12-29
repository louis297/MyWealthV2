import { Link, useSearchParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { CheckField, Muted, Page, PageHeading, recordLinkClass, StatusBadge } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { formatUnitPrice, fundStatusTone, openErrorsOf, waitsClass } from "@/features/managedFunds/fundText";
import { type ManagedFund, useGetManagedFundsQuery } from "@/features/managedFunds/managedFundsApi";
import { formatUnits } from "@/features/managedFunds/units";
import { canManageManagedFunds } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";
import { cn } from "cn";

function LastPrice({ unit }: { unit: ManagedFund["unit"] }) {
  if (!unit) {
    return <>No unit</>;
  }
  return unit.lastPrice ? (
    <>
      {formatUnitPrice(unit.lastPrice.price)}
      <span className="block text-xs text-muted-foreground">{`for ${unit.lastPrice.date}`}</span>
    </>
  ) : (
    <>Not priced yet</>
  );
}

/** adviser-portal-fund-pricing-errors PE26. */
function OpenPricingErrors({ fund }: { fund: ManagedFund }) {
  const open = openErrorsOf(fund);
  return open ? (
    <span className={cn("block text-xs", waitsClass)}>
      <Link to={open.to} className={recordLinkClass}>{open.sentence}</Link>
    </span>
  ) : null;
}

/** adviser-portal-managed-funds "The list of the funds" (FU3). */
export function ManagedFundsPage() {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const [params, setParams] = useSearchParams();
  const page = Number(params.get("page") || "1") || 1;
  const withClosed = params.get("closed") === "1";
  const { data, isError } = useGetManagedFundsQuery({ enabledOnly: !withClosed, page, pageSize: 20 });

  function goTo(next: number, closed: boolean) {
    setParams({ ...(closed ? { closed: "1" } : {}), page: String(next) });
  }

  return (
    <Page>
      <PageHeading
        title="Funds"
        actions={canManageManagedFunds(role) ? (
          <Link to="/managed-funds/new" className={cn(buttonVariants({ size: "sm" }))}>
            New fund
          </Link>
        ) : null}
      />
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
                  <TableHead>Name</TableHead>
                  <TableHead>Base currency</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>Valued through</TableHead>
                  <TableHead numeric>Last unit price</TableHead>
                  <TableHead numeric>Units on issue</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((item) => (
                  <TableRow key={item.id}>
                    <TableCell>
                      <Link to={`/managed-funds/${item.id}`} className={recordLinkClass}>
                        {item.name}
                      </Link>
                      {item.unit?.heldDate ? (
                        <span className={cn("block text-xs", waitsClass)}>{`The unit price of ${item.unit.heldDate} is held.`}</span>
                      ) : null}
                      <OpenPricingErrors fund={item} />
                    </TableCell>
                    <TableCell>{item.baseCurrency}</TableCell>
                    <TableCell>
                      <StatusBadge status={item.status} tone={fundStatusTone(item.status)} />
                    </TableCell>
                    <TableCell>{item.valuedThrough ?? "Not valued yet"}</TableCell>
                    <TableCell numeric>
                      <LastPrice unit={item.unit} />
                    </TableCell>
                    <TableCell numeric>{item.unit ? formatUnits(item.unit.unitsOnIssue) : null}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={(next) => goTo(next, withClosed)} />
    </Page>
  );
}
