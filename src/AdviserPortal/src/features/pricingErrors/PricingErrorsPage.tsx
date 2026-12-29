import { Link } from "react-router";
import { CheckField, FilterBar, Muted, recordLinkClass, Section, SelectField } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { NoUnit } from "@/features/managedFunds/NoUnit";
import { useListParams } from "@/features/managedFunds/useListParams";
import { type PricingErrorSummary, useGetPricingErrorsQuery } from "@/features/pricingErrors/pricingErrorsApi";
import { PricingErrorStatus } from "@/features/pricingErrors/PricingErrorStatus";
import { differenceText, errorDays, errorStatusWords } from "@/features/pricingErrors/pricingErrorText";
import { Reaches } from "@/features/pricingErrors/Threshold";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

function ErrorTable({ errors, base }: { errors: PricingErrorSummary[]; base: string }) {
  const { money } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Pricing errors">
          <TableHeader>
            <TableRow>
              <TableHead>Days</TableHead>
              <TableHead>Status</TableHead>
              <TableHead numeric>Largest difference</TableHead>
              <TableHead numeric>Deals</TableHead>
              <TableHead numeric>The firm pays</TableHead>
              <TableHead>Found on</TableHead>
              <TableHead>Entered</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {errors.map((error) => (
              <TableRow key={error.id}>
                <TableCell>
                  <Link to={`${base}/pricing-errors/${error.id}`} className={recordLinkClass}>{errorDays(error)}</Link>
                  {error.dayCount > 1 ? <span className="block text-xs text-muted-foreground">{`${error.dayCount} days`}</span> : null}
                </TableCell>
                <TableCell><PricingErrorStatus error={error} /></TableCell>
                <TableCell numeric>
                  {differenceText(error.largestErrorPercent)}
                  <Reaches reaches={error.reachesThreshold} />
                </TableCell>
                <TableCell numeric>{error.dealCount}</TableCell>
                <TableCell numeric>{money(error.firmPaymentAmount, error.currency)}</TableCell>
                <TableCell>{error.foundOn}</TableCell>
                <TableCell>{formatInstant(error.enteredAt)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function ErrorList() {
  const { fund, base } = useFundPage();
  const { page, value, change, goTo } = useListParams();
  const [status, open] = [value("status"), value("open") === "true"];
  const { data, isError } = useGetPricingErrorsQuery({ fundId: fund.id, status, open, page, pageSize: 20 });
  return (
    <>
      <FilterBar>
        <SelectField id="pricing-errors-status" label="Status" value={status} onChange={(event) => change({ status: event.target.value })}>
          <SelectItem value="">All</SelectItem>
          {Object.entries(errorStatusWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
        </SelectField>
        <CheckField checked={open} onChange={(event) => change({ open: event.target.checked ? "true" : "" })}>Open only</CheckField>
      </FilterBar>
      {!data ? (
        <Muted>{isError ? "The pricing errors could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>{status || open ? "No pricing error matches these filters." : "This fund has no pricing error."}</Muted>
      ) : (
        <ErrorTable errors={data.items} base={base} />
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </>
  );
}

/** adviser-portal-fund-pricing-errors "The pricing errors of a fund" (PE7). */
export function PricingErrorsPage() {
  const { fund, base, mayChange } = useFundPage();
  if (!fund.unit) {
    return <NoUnit />;
  }
  return (
    <Section
      title="Pricing errors"
      actions={mayChange ? <Link to={`${base}/pricing-errors/new`} className={cn(buttonVariants({ size: "sm" }))}>Record a pricing error</Link> : null}
    >
      <Muted>
        A pricing error is your firm's record that the published price of one or more days was wrong, with the net asset value each
        day should have had. A published price is never changed. The platform measures the difference and lists who dealt at the
        price; two people of your firm say whether the error is material.
      </Muted>
      <p className="text-sm">
        <Link to={`${base}/price-checks`} className={recordLinkClass}>Check past prices</Link>
      </p>
      <ErrorList />
    </Section>
  );
}
