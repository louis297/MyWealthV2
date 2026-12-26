import { useState } from "react";
import { Link } from "react-router";
import { CheckField, Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetFundChargePaymentsQuery } from "@/features/fundCharges/fundChargesApi";
import { FundChargePaymentStatus } from "@/features/fundCharges/FundChargePaymentStatus";
import { chargeName, paymentFailureWords } from "@/features/fundCharges/fundChargeText";
import { useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { Pager } from "@/shared/components/Pager";
import { formatInstant } from "@/shared/time/instant";

/** The payments of a fund, or of one expense of it, the latest period first, with a pager of their own. */
export function FundChargePaymentTable({ open, fundExpenseId, none }: { open?: boolean; fundExpenseId?: string; none: string }) {
  const { fund, base } = useFundPage();
  const { amount } = useMoney();
  const [page, setPage] = useState(1);
  const { data, isError } = useGetFundChargePaymentsQuery({ fundId: fund.id, open, fundExpenseId, page, pageSize: 20 });

  if (!data) {
    return <Muted>{isError ? "The payments could not be read." : "Loading…"}</Muted>;
  }
  return (
    <>
      {data.items.length === 0 ? (
        <Muted>{none}</Muted>
      ) : (
        <Card className="gap-0 py-0">
          <CardContent className="px-0">
            <Table aria-label="Fund charge payments">
              <TableHeader>
                <TableRow>
                  <TableHead>Charge</TableHead>
                  <TableHead>Period</TableHead>
                  <TableHead numeric>Days</TableHead>
                  <TableHead numeric>Amount</TableHead>
                  <TableHead>Reference</TableHead>
                  <TableHead>Status</TableHead>
                  <TableHead>Paid</TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                {data.items.map((payment) => (
                  <TableRow key={payment.id}>
                    <TableCell>
                      <Link to={`${base}/charges/payments/${payment.id}`} className={recordLinkClass}>{chargeName(payment)}</Link>
                    </TableCell>
                    <TableCell>{`${payment.periodFrom} to ${payment.periodTo}`}</TableCell>
                    <TableCell numeric>{payment.days}</TableCell>
                    <TableCell numeric>{amount(payment.amount, payment.currency)}</TableCell>
                    <TableCell>{payment.reference}</TableCell>
                    <TableCell>
                      <FundChargePaymentStatus status={payment.status} />
                      {payment.failure ? (
                        <span className="block text-xs text-muted-foreground">{paymentFailureWords[payment.failure] ?? payment.failure}</span>
                      ) : null}
                    </TableCell>
                    <TableCell>{payment.paidAt ? formatInstant(payment.paidAt) : null}</TableCell>
                  </TableRow>
                ))}
              </TableBody>
            </Table>
          </CardContent>
        </Card>
      )}
      <Pager page={page} pageSize={20} totalCount={data.totalCount} onPage={setPage} />
    </>
  );
}

/** adviser-portal-fund-charges "Payments" (FC11): those that are not paid, to start. */
export function FundChargePaymentsSection() {
  const [withPaid, setWithPaid] = useState(false);
  return (
    <Section title="Payments">
      <CheckField checked={withPaid} onChange={(event) => setWithPaid(event.target.checked)}>
        Show paid
      </CheckField>
      <FundChargePaymentTable
        key={String(withPaid)} open={withPaid ? undefined : true}
        none={withPaid ? "No payment." : "No payment is open."}
      />
    </Section>
  );
}
