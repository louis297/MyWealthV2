import { useState } from "react";
import { Link } from "react-router";
import { Muted, recordLinkClass } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Fold } from "@/features/advice/Fold";
import { formatUnitPrice, useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { formatUnits } from "@/features/managedFunds/units";
import { type PricingError, type PricingErrorDeal, useGetPricingErrorDealsQuery } from "@/features/pricingErrors/pricingErrorsApi";
import { dealKindWords } from "@/features/pricingErrors/pricingErrorText";
import { formWords } from "@/features/unitDealing/dealingText";
import { Pager } from "@/shared/components/Pager";

function DealTable({ deals, currency }: { deals: PricingErrorDeal[]; currency: string }) {
  const { money } = useMoney();
  const dealt = (units: number, amount: number) => `${formatUnits(units)} units, ${money(amount, currency)}`;
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Deals">
          <TableHeader>
            <TableRow>
              <TableHead>Pricing day</TableHead>
              <TableHead>Kind</TableHead>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead numeric>Published price</TableHead>
              <TableHead numeric>Correct price</TableHead>
              <TableHead numeric>As dealt</TableHead>
              <TableHead numeric>At the correct price</TableHead>
              <TableHead numeric>Units short</TableHead>
              <TableHead numeric>Money short</TableHead>
              <TableHead numeric>Difference</TableHead>
              <TableHead />
            </TableRow>
          </TableHeader>
          <TableBody>
            {deals.map((deal, index) => (
              <TableRow key={deal.dealingInstructionId ?? deal.fundTaxLineId ?? index}>
                <TableCell>{deal.pricingDay}</TableCell>
                <TableCell>
                  {dealKindWords[deal.kind] ?? deal.kind}
                  {deal.form ? <span className="block text-xs text-muted-foreground">{formWords[deal.form] ?? deal.form}</span> : null}
                </TableCell>
                <TableCell><Link to={`/customers/${deal.customerId}`} className={recordLinkClass}>{deal.customerName}</Link></TableCell>
                <TableCell><Link to={`/accounts/${deal.accountId}`} className={recordLinkClass}>{deal.accountName}</Link></TableCell>
                <TableCell numeric>{formatUnitPrice(deal.publishedPrice)}</TableCell>
                <TableCell numeric>{formatUnitPrice(deal.correctPrice)}</TableCell>
                <TableCell numeric>{dealt(deal.units, deal.amount)}</TableCell>
                <TableCell numeric>{dealt(deal.correctUnits, deal.correctAmount)}</TableCell>
                <TableCell numeric>{formatUnits(deal.unitsShort)}</TableCell>
                <TableCell numeric>{money(deal.cashShort, currency)}</TableCell>
                <TableCell numeric>{money(deal.loss, currency)}</TableCell>
                <TableCell>
                  {/* Point 13: a deal of tax links to the tax lines of its account, from the cut that has that page. */}
                  {deal.dealingInstructionId ? (
                    <Link to={`/dealing-instructions/${deal.dealingInstructionId}`} className={recordLinkClass}>Instruction</Link>
                  ) : null}
                </TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function DealList({ error }: { error: PricingError }) {
  const { fund } = useFundPage();
  const [page, setPage] = useState(1);
  const { data, isError } = useGetPricingErrorDealsQuery({ fundId: fund.id, errorId: error.id, page, pageSize: 20 });
  return (
    <div data-slot="deals" className="flex flex-col gap-4">
      {!data ? (
        <Muted>{isError ? "The deals could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>Nobody dealt at a price of this error.</Muted>
      ) : (
        <DealTable deals={data.items} currency={error.currency} />
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={setPage} />
      <Muted>
        A figure below 0 is what the account got more than at the correct price. The difference of a deal is in money, at the correct
        price of its day. No interest is added.
      </Muted>
    </div>
  );
}

/** adviser-portal-fund-pricing-errors "Deals" (PE24): read only when it is opened. */
export function PricingErrorDeals({ error }: { error: PricingError }) {
  return (
    <section>
      <Fold label="Deals">
        <DealList error={error} />
      </Fold>
    </section>
  );
}
