import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { PricingErrorNotice } from "@/features/pricingErrors/PricingErrorNotice";
import { canReadManagedFunds } from "@/features/session/roles";
import type { Transaction, TransactionPricingErrorCompensation } from "@/features/transactions/transactionsApi";
import { FundName } from "@/features/unitDealing/FundName";

const compensationSentences: Record<string, string> = {
  UnitIssue: "These units were issued at no cost, for a pricing error of the fund: the units the account was short of.",
  UnitCompensation:
    "This money was paid for a pricing error of the fund. Until the fund has paid it into the client money account it can buy and cannot be withdrawn.",
};

/** adviser-portal-fund-pricing-errors PE29, PE31: what an account was given for a pricing error. An Adviser opens no page of a fund,
 * so the fund is text and the error has no link. */
export function PricingErrorCompensationBlock({ compensation, type }: { compensation: TransactionPricingErrorCompensation; type: string }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const sentence = compensationSentences[type];
  return (
    <Section title="Pricing error compensation">
      <DetailGrid>
        <DetailItem label="Fund"><FundName item={compensation} /></DetailItem>
        {canReadManagedFunds(role) ? (
          <DetailItem label="Pricing error">
            <Link to={`/managed-funds/${compensation.managedFundId}/pricing-errors/${compensation.pricingErrorId}`} className={recordLinkClass}>
              Open the pricing error
            </Link>
          </DetailItem>
        ) : null}
      </DetailGrid>
      <div className="text-sm"><PricingErrorNotice document={compensation.documents.notice} /></div>
      {sentence ? <p className="text-sm">{sentence}</p> : null}
      <Muted>A compensation for a pricing error is corrected by its fund.</Muted>
    </Section>
  );
}

/** adviser-portal-fund-pricing-errors PE30: the firm's payment, on a Transaction of an account of the fund. */
export function PricingErrorPaymentBlock({ payment }: { payment: NonNullable<Transaction["pricingErrorPayment"]> }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const base = `/managed-funds/${payment.managedFundId}`;
  return (
    <Section title="Pricing error payment">
      <p className="text-sm">The firm's payment into the fund for a pricing error.</p>
      {canReadManagedFunds(role) ? (
        <p className="flex flex-wrap gap-4 text-sm">
          <Link to={base} className={recordLinkClass}>Fund</Link>
          <Link to={`${base}/pricing-errors/${payment.pricingErrorId}`} className={recordLinkClass}>Pricing error</Link>
        </p>
      ) : null}
    </Section>
  );
}
