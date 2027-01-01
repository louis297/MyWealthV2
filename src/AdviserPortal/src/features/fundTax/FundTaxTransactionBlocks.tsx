import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { outcomeWords } from "@/features/fundTax/fundTaxText";
import { canReadManagedFunds } from "@/features/session/roles";
import type { Transaction, TransactionFundTax } from "@/features/transactions/transactionsApi";
import { FundName } from "@/features/unitDealing/FundName";

/** adviser-portal-fund-tax FT33: the tax line behind units that were cancelled or issued. An Adviser opens no page of a fund. */
export function FundTaxBlock({ tax, accountId }: { tax: TransactionFundTax; accountId: string | undefined }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return (
    <Section title="Fund tax">
      <DetailGrid>
        <DetailItem label="Fund"><FundName item={tax} /></DetailItem>
        <DetailItem label="Quarter">{`${tax.from} to ${tax.to}, tax year ${tax.taxYear}`}</DetailItem>
        <DetailItem label="Outcome">{outcomeWords[tax.outcome] ?? tax.outcome}</DetailItem>
      </DetailGrid>
      {accountId ? (
        <p className="flex flex-wrap gap-4 text-sm">
          <Link to={`/accounts/${accountId}/fund-tax`} className={recordLinkClass}>Tax of this account</Link>
          {canReadManagedFunds(role) ? (
            <Link to={`/managed-funds/${tax.managedFundId}/tax/quarters/${tax.fundTaxQuarterId}?accountId=${accountId}`} className={recordLinkClass}>
              Tax quarter
            </Link>
          ) : null}
        </p>
      ) : null}
    </Section>
  );
}

/** adviser-portal-fund-tax FT34: the payment of a quarter, or its refund, on a Transaction of an account of the fund. */
export function FundTaxPaymentBlock({ payment, type }: { payment: NonNullable<Transaction["fundTaxPayment"]>; type: string }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  return (
    <Section title="Fund tax payment">
      <p className="text-sm">
        {type === "TransferIn"
          ? "A refund of the tax of a quarter from Inland Revenue, recorded from a line of the fund's bank account."
          : "The tax of a quarter that the fund paid to Inland Revenue, recorded from a line of the fund's bank account."}
      </p>
      {canReadManagedFunds(role) ? (
        <Link to={`/managed-funds/${payment.managedFundId}/tax/quarters/${payment.fundTaxQuarterId}`} className={`${recordLinkClass} self-start text-sm`}>
          Tax quarter
        </Link>
      ) : null}
      <Muted>A recorded tax payment is corrected by an adjustment.</Muted>
    </Section>
  );
}
