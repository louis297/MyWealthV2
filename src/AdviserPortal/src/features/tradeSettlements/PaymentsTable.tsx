import { Muted } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { paymentStatusLabel } from "@/features/tradeSettlements/tradeSettlementLabels";
import { paymentFailureLabel } from "@/features/withdrawals/withdrawalLabels";
import { formatInstant } from "@/shared/time/instant";

/** An outgoing payment that the platform sent to the bank for a settlement. */
export type OutgoingPayment = { status: string; attempts: number; lastFailure: string | null; createdAt: string };

/** The outgoing payments of a trade settlement, of a dealing settlement and of a fund charge payment. */
export function PaymentsTable({ payments }: { payments: OutgoingPayment[] }) {
  return payments.length === 0 ? (
    <Muted>No payment.</Muted>
  ) : (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Payments">
          <TableHeader>
            <TableRow>
              <TableHead>Created</TableHead>
              <TableHead>Status</TableHead>
              <TableHead numeric>Attempts</TableHead>
              <TableHead>Last failure</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {payments.map((payment) => (
              <TableRow key={payment.createdAt}>
                <TableCell>{formatInstant(payment.createdAt)}</TableCell>
                <TableCell>{paymentStatusLabel(payment.status)}</TableCell>
                <TableCell numeric>{payment.attempts}</TableCell>
                <TableCell>{payment.lastFailure ? paymentFailureLabel(payment.lastFailure) : "—"}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}
