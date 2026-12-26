import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, MaybeLink, Muted, Section } from "@/components/portal";
import { fundChargeKindWords } from "@/features/fundCharges/fundChargeText";
import { canReadManagedFunds } from "@/features/session/roles";
import type { TransactionFundCharge } from "@/features/transactions/transactionsApi";

/** adviser-portal-fund-charges FC18: the section Fund charge of the page of a Transaction, in the place of its "Reverse". */
export function FundChargeBlock({ charge }: { charge: TransactionFundCharge }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const may = canReadManagedFunds(role);
  const base = `/managed-funds/${charge.managedFundId}`;
  return (
    <Section title="Fund charge">
      <DetailGrid>
        <DetailItem label="Fund">
          <MaybeLink to={base} may={may}>{charge.managedFundName}</MaybeLink>
        </DetailItem>
        <DetailItem label="Kind">{fundChargeKindWords[charge.kind] ?? charge.kind}</DetailItem>
        {charge.fundExpenseName ? <DetailItem label="Expense">{charge.fundExpenseName}</DetailItem> : null}
        <DetailItem label="Period">{`${charge.periodFrom} to ${charge.periodTo}`}</DetailItem>
        <DetailItem label="Payment">
          <MaybeLink to={`${base}/charges/payments/${charge.fundChargePaymentId}`} may={may}>Payment</MaybeLink>
        </DetailItem>
      </DetailGrid>
      <Muted>A fund charge that was wrongly paid is corrected by an adjustment.</Muted>
    </Section>
  );
}
