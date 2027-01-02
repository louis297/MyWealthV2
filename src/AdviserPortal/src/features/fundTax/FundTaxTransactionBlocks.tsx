import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, MaybeLink, Muted, recordLinkClass, Section } from "@/components/portal";
import { sizeOf } from "@/features/fundTax/fundTaxPaymentSums";
import { outcomeWords, quarterName } from "@/features/fundTax/fundTaxText";
import { canReadManagedFunds } from "@/features/session/roles";
import type { Transaction, TransactionFundTax } from "@/features/transactions/transactionsApi";
import { FundName } from "@/features/unitDealing/FundName";
import { formatMoney } from "@/shared/format/money";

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

/** The currency of the tax of a fund (fund-tax R29). */
const taxCurrency = "NZD";

/** adviser-portal-fund-tax FT34: the payment of one or more quarters, or a refund, on a Transaction of an account of the fund. */
export function FundTaxPaymentBlock({ payment, type }: { payment: NonNullable<Transaction["fundTaxPayment"]>; type: string }) {
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { quarters, difference } = payment;
  return (
    <Section title="Fund tax payment">
      <p className="text-sm">
        {type === "TransferIn"
          ? "A refund of the tax of a quarter from Inland Revenue, recorded from a line of the fund's bank account."
          : "The tax of a quarter that the fund paid to Inland Revenue, recorded from a line of the fund's bank account."}
      </p>
      <ul className="flex flex-col gap-1 text-sm">
        {quarters.map((quarter) => (
          <li key={quarter.fundTaxQuarterId}>
            <MaybeLink to={`/managed-funds/${payment.managedFundId}/tax/quarters/${quarter.fundTaxQuarterId}`} may={canReadManagedFunds(role)}>
              {quarterName(quarter)}
            </MaybeLink>
            {quarters.length > 1 ? `: ${formatMoney(quarter.amount, taxCurrency, 2)}` : null}
          </li>
        ))}
      </ul>
      {difference === 0 ? null : (
        <p className="text-sm">
          {`The bank's line has a difference of ${formatMoney(sizeOf(difference), taxCurrency, 2)} from ${quarters.length > 1 ? "these amounts" : "the amount settled"}: ${payment.differenceReason}`}
        </p>
      )}
      <Muted>A recorded tax payment is corrected by an adjustment.</Muted>
    </Section>
  );
}
