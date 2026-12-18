import { useAppSelector } from "@/app/hooks";
import { MaybeLink, Section } from "@/components/portal";
import { canAccessAccounts } from "@/features/session/roles";
import type { Transaction } from "@/features/transactions/transactionsApi";
import { formatMoney } from "@/shared/format/money";

/**
 * FA27: the "Advisory fee" section of an advisory fee collection on `/transactions/:id`: what it collected of which
 * charge, and a link to the charge.
 */
export function AdvisoryFeeCollectionBlock({
  transaction,
  places,
}: {
  transaction: Transaction;
  places: (currency: string) => number | undefined;
}) {
  // adviser-portal-compliance-officer-accounts CO5: the charge is a page under the tab Advisory fee, which a
  // ComplianceOfficer does not open, so the link is text for the role.
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const fee = transaction.advisoryFee;
  const leg = transaction.cash.find((item) => item.role === "Fee");
  if (!fee || !leg) {
    return null;
  }
  const money = (value: number) => formatMoney(value, leg.currency, places(leg.currency));
  const collected = Math.abs(leg.amount);
  const period = `${fee.periodFrom} to ${fee.periodTo} (${fee.days} days)`;
  const sentence =
    collected < fee.chargeAmount
      ? `This transaction collected ${money(collected)} of the charge of ${money(fee.chargeAmount)} for ${period}.`
      : `This transaction collected the charge of ${money(fee.chargeAmount)} for ${period}.`;
  return (
    <Section title="Advisory fee">
      <p className="text-sm">{sentence}</p>
      <MaybeLink to={`/accounts/${leg.accountId}/advisory-fee/charges/${fee.chargeId}`} may={canAccessAccounts(role)}>
        View the charge
      </MaybeLink>
    </Section>
  );
}
