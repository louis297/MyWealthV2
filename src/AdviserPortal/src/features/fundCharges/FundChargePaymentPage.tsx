import { type ReactNode, useState } from "react";
import { Link, useParams } from "react-router";
import { DetailGrid, DetailItem, Messages, Muted, recordLinkClass, Section } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isNotFound } from "@/features/dueDiligence/problems";
import { type FundChargePayment, useGetFundChargePaymentQuery, usePayFundChargePaymentMutation } from "@/features/fundCharges/fundChargesApi";
import { FundChargePaymentStatus } from "@/features/fundCharges/FundChargePaymentStatus";
import { accruedText, chargeName, paymentFailureWords } from "@/features/fundCharges/fundChargeText";
import { FundDialog } from "@/features/managedFunds/FundDialog";
import { useMoney, waitsClass } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { PaymentsTable } from "@/features/tradeSettlements/PaymentsTable";
import { formatInstant } from "@/shared/time/instant";

/** A side of the payment, with what its account is. The server masks the number. */
function BankAccount({ account, what }: { account: FundChargePayment["payee"]; what: string }) {
  return account ? (
    <>
      {account.accountName}
      {account.accountNumber ? <> <span className="whitespace-nowrap">{account.accountNumber}</span></> : null}
      <span className="block text-xs text-muted-foreground">{what}</span>
    </>
  ) : (
    <>—</>
  );
}

function Grid({ payment, base }: { payment: FundChargePayment; base: string }) {
  const { money } = useMoney();
  return (
    <Card>
      <CardContent>
        <DetailGrid>
          <DetailItem label="Charge">
            {payment.fundExpenseId ? (
              <Link to={`${base}/charges/expenses/${payment.fundExpenseId}`} className={recordLinkClass}>{chargeName(payment)}</Link>
            ) : (
              chargeName(payment)
            )}
          </DetailItem>
          <DetailItem label="Period">
            {`${payment.periodFrom} to ${payment.periodTo} `}
            <span className="whitespace-nowrap">{`(${payment.days} days)`}</span>
          </DetailItem>
          <DetailItem label="Accrued in the period">{`${accruedText(payment.accruedAmount)} ${payment.currency}`}</DetailItem>
          <DetailItem label="Amount">{money(payment.amount, payment.currency)}</DetailItem>
          {payment.averageBase === null ? null : (
            <DetailItem label="Average assets of the period">{money(payment.averageBase, payment.currency)}</DetailItem>
          )}
          <DetailItem label="Reference">{payment.reference}</DetailItem>
          <DetailItem label="From"><BankAccount account={payment.payingAccount} what="Fund bank account" /></DetailItem>
          <DetailItem label="To"><BankAccount account={payment.payee} what="Firm bank account" /></DetailItem>
          {payment.requestedBy ? <DetailItem label="Asked for by">{payment.requestedBy.name}</DetailItem> : null}
          <DetailItem label="Paid">{payment.paidAt ? formatInstant(payment.paidAt) : "Not paid yet"}</DetailItem>
          {payment.transactionId ? (
            <DetailItem label="Transaction">
              <Link to={`/transactions/${payment.transactionId}`} className={recordLinkClass}>Transaction</Link>
            </DetailItem>
          ) : null}
        </DetailGrid>
      </CardContent>
    </Card>
  );
}

/** Why the payment waits, or how it failed. */
function Waits({ payment }: { payment: FundChargePayment }) {
  const sentences: ReactNode[] = [];
  if (payment.status === "AwaitingCash") {
    sentences.push("The fund's account cannot pay this yet. Redemptions that are owed come first.");
  }
  if (payment.status === "PaymentFailed" && payment.failure) {
    sentences.push(paymentFailureWords[payment.failure] ?? payment.failure);
  }
  if (payment.failure === "NoBankAccount") {
    sentences.push(
      `The fund needs an open account and an active bank account in ${payment.currency}, and the firm an active bank account in ${payment.currency}. The platform team records the bank accounts.`,
    );
  }
  return sentences.length > 0 ? (
    <div className={`flex flex-col gap-1 text-sm ${waitsClass}`}>
      {sentences.map((sentence, index) => <p key={index}>{sentence}</p>)}
    </div>
  ) : null;
}

/** The words of the way on that a person has, or null: the platform sends every other payment itself. */
const payWords = (status: string) => (status === "AwaitingCash" ? "Pay" : status === "PaymentFailed" ? "Pay again" : null);

/** adviser-portal-fund-charges "The page of a payment" (FC12, FC13). */
export function FundChargePaymentPage() {
  const { paymentId = "" } = useParams();
  const { fund, base, mayChange } = useFundPage();
  const { money } = useMoney();
  const { data: payment, error, refetch } = useGetFundChargePaymentQuery({ fundId: fund.id, paymentId });
  const [pay] = usePayFundChargePaymentMutation();
  const [asked, setAsked] = useState(false);
  const [messages, setMessages] = useState<string[]>([]);
  const all = <p className="text-sm"><Link to={`${base}/charges`} className={recordLinkClass}>All charges</Link></p>;

  if (isNotFound(error)) {
    return (
      <Section title="Fund charge payment">
        <Muted>This fund has no such payment.</Muted>
        {all}
      </Section>
    );
  }
  if (!payment) {
    return <Muted>{error ? "The payment could not be read." : "Loading…"}</Muted>;
  }

  const words = payWords(payment.status);
  return (
    <div className="flex flex-col gap-6">
      <Section
        title={
          <span className="flex flex-wrap items-center gap-2">
            Fund charge payment
            <span className="text-sm font-normal text-muted-foreground"><FundChargePaymentStatus status={payment.status} /></span>
          </span>
        }
        actions={mayChange && words ? (
          <Button type="button" size="sm" variant="outline" onClick={() => setAsked(true)}>{words}</Button>
        ) : null}
      >
        <Messages messages={messages} />
        <Waits payment={payment} />
        <Grid payment={payment} base={base} />
        {payment.kind === "ManagementFee" ? (
          <Muted>The platform stored this payment after the month ended. Nobody asked for it.</Muted>
        ) : null}
        {all}
      </Section>
      <Section title="Payments">
        <PaymentsTable payments={payment.payments} />
      </Section>
      {asked && words ? (
        <FundDialog
          title={`Pay ${money(payment.amount, payment.currency)} to the firm?`}
          sentences={["The fund's bank account pays the firm's bank account."]}
          action={words}
          send={() => {
            setMessages([]);
            return pay({ fundId: fund.id, paymentId, rowVersion: payment.rowVersion }).unwrap();
          }}
          onConflict={() => {
            setMessages(["Another person changed this payment. It is shown as it is now."]);
            void refetch();
          }}
          onClose={() => setAsked(false)}
        />
      ) : null}
    </div>
  );
}
