import type { ReactNode } from "react";
import { Link } from "react-router";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { formatUnitPrice, useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { basisWords } from "@/features/managedFunds/unitPriceText";
import { formatUnits } from "@/features/managedFunds/units";
import type { PricingError } from "@/features/pricingErrors/pricingErrorsApi";
import { differenceText, outcomeWords } from "@/features/pricingErrors/pricingErrorText";
import { Reaches, Threshold } from "@/features/pricingErrors/Threshold";
import { formatAmount } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";

type OfError = { error: PricingError };

/** The management fee of the value that was not there, with the 8 decimals the server keeps. */
const feeText = (amount: number) => formatAmount(amount, 8);

/** A text of the firm, with its lines as they were written. */
function Written({ children }: { children: string }) {
  return <span className="break-words whitespace-pre-wrap">{children}</span>;
}

/** PE11: what an error waits for, in one sentence. */
export function WhatItWaitsFor({ error }: OfError) {
  const { fund } = useFundPage();
  const heldDate = fund.unit?.heldDate;
  const sentences: Record<string, string> = {
    Draft: "A draft. It posts nothing and tells nobody. Propose its outcome when the figures are right.",
    Proposed: error.proposal
      ? `Proposed as ${outcomeWords[error.proposal.outcome] ?? error.proposal.outcome} by ${error.proposal.proposedBy.name}. It waits for a second TenantAdmin.`
      : "",
    Approved: [
      "Approved. The next valuation run applies it, in the dealing of the next pricing day whose price is published. The run is every day at 13:00 UTC. Nothing is posted until then.",
      ...(heldDate ? [`The held price of ${heldDate} holds this too.`] : []),
    ].join(" "),
    Applied: error.settled
      ? `Applied on ${error.appliedDay} and settled.`
      : `Applied on ${error.appliedDay}, not settled: the firm's payment, a payment of the fund to a former unit holder, or a payment outside the platform is still open.`,
    NotMaterial:
      "Two people of your firm decided that this error is not material. Nothing was issued or paid and no notice was made. The figures stay as they were worked out. Its days can be named in a later pricing error.",
  };
  return <p className="text-sm">{sentences[error.status]}</p>;
}

/** PE12: when it was found and entered, how large it is, and the two texts as written. */
export function TheRecord({ error }: OfError) {
  return (
    <>
      <Card>
        <CardContent className="flex flex-col gap-4">
          <DetailGrid>
            <DetailItem label="Found on">{error.foundOn}</DetailItem>
            <DetailItem label="Entered">{`${error.enteredBy.name}, ${formatInstant(error.enteredAt)}`}</DetailItem>
            <DetailItem label="Deals">{error.dealCount}</DetailItem>
            <DetailItem label="Largest difference">
              {differenceText(error.largestErrorPercent)}
              <Reaches reaches={error.reachesThreshold} />
            </DetailItem>
          </DetailGrid>
          <dl className="flex flex-col gap-4">
            <DetailItem label="Cause"><Written>{error.cause}</Written></DetailItem>
            <DetailItem label="What the notice tells a unit holder"><Written>{error.noticeText ?? "Not written yet."}</Written></DetailItem>
          </dl>
        </CardContent>
      </Card>
      <Muted>
        The threshold is a setting of the fund. Whether the error is material is decided by two people of your firm, not by this
        figure.
      </Muted>
    </>
  );
}

export function Days({ error }: OfError) {
  const { base } = useFundPage();
  const { amount } = useMoney();
  return (
    <Section title="Days">
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Days">
            <TableHeader>
              <TableRow>
                <TableHead>Pricing day</TableHead>
                <TableHead>Basis</TableHead>
                <TableHead numeric>Published price</TableHead>
                <TableHead numeric>Correct price</TableHead>
                <TableHead numeric>Difference</TableHead>
                <TableHead numeric>Threshold</TableHead>
                <TableHead numeric>Net asset value used</TableHead>
                <TableHead numeric>Correct net asset value</TableHead>
                <TableHead numeric>Too high by</TableHead>
                <TableHead numeric>Units on issue</TableHead>
                <TableHead numeric>Management fee on value that was not there</TableHead>
                <TableHead numeric>Deals</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {error.days.map((day) => (
                <TableRow key={day.date}>
                  <TableCell>
                    <Link to={`${base}/unit-prices/${day.date}`} className={recordLinkClass}>{day.date}</Link>
                  </TableCell>
                  <TableCell>{basisWords[day.basis] ?? day.basis}</TableCell>
                  <TableCell numeric>{formatUnitPrice(day.publishedPrice, day.priceDecimals)}</TableCell>
                  <TableCell numeric>{formatUnitPrice(day.correctPrice, day.priceDecimals)}</TableCell>
                  <TableCell numeric>{differenceText(day.errorPercent)}</TableCell>
                  <TableCell numeric><Threshold percent={day.thresholdPercent} reaches={day.reachesThreshold} /></TableCell>
                  <TableCell numeric>{amount(day.pricedNetAssetValue, error.currency)}</TableCell>
                  <TableCell numeric>{amount(day.correctNetAssetValue, error.currency)}</TableCell>
                  <TableCell numeric>{amount(day.overstatement, error.currency)}</TableCell>
                  <TableCell numeric>{formatUnits(day.unitsOnIssue)}</TableCell>
                  <TableCell numeric>{feeText(day.managementFeeExcess)}</TableCell>
                  <TableCell numeric>{day.dealCount}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Muted>
        The correct price is the correct net asset value divided by the units the published price was worked out with. The difference
        is a percentage of the correct price.
      </Muted>
    </Section>
  );
}

export function Totals({ error: { totals, currency } }: OfError) {
  const { money } = useMoney();
  /** Three figures are null until the error is applied. */
  const applied = (figure: number | null, text: (figure: number) => string) => (figure === null ? "Not applied yet" : text(figure));
  const inMoney = (figure: number) => money(figure, currency);
  return (
    <Section title="Totals">
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Accounts that got too little">{totals.disadvantagedCount}</DetailItem>
            <DetailItem label="Accounts that got too much">{totals.advantagedCount}</DetailItem>
            <DetailItem label="Accounts with no difference">{totals.unaffectedCount}</DetailItem>
            <DetailItem label="Owed to those who got too little">{inMoney(totals.compensation)}</DetailItem>
            <DetailItem label="Below the least compensation">
              {`${totals.belowMinimumCount} account(s), ${inMoney(totals.belowMinimumAmount)}`}
              <span className="block text-xs text-muted-foreground">
                {totals.minimumCompensationAmount === 0 ? "No least compensation" : `Least compensation ${inMoney(totals.minimumCompensationAmount)}`}
              </span>
            </DetailItem>
            <DetailItem label="Units issued">{applied(totals.unitsIssued, formatUnits)}</DetailItem>
            <DetailItem label="Paid into accounts">{applied(totals.amountPaid, inMoney)}</DetailItem>
            <DetailItem label="To pay outside the platform">{applied(totals.amountOutsidePlatform, inMoney)}</DetailItem>
            <DetailItem label="What the fund lost">{inMoney(totals.fundLoss)}</DetailItem>
            <DetailItem label="Management fee on value that was not there">{`${feeText(totals.managementFeeExcess)} ${currency}`}</DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
      <Muted>An account that got too much keeps it. Your firm pays that amount into the fund.</Muted>
    </Section>
  );
}

const paymentStatusWords: Record<string, string> = { AwaitingReceipt: "Waiting for the firm's payment", Received: "Received" };

/** PE13: what becomes of the firm's payment; a received one needs no sentence. */
function paymentSentence({ status, currency, firmPayment }: PricingError, amount: string): string | null {
  if (firmPayment.status === "Received") {
    return null;
  }
  if (firmPayment.status === "AwaitingReceipt") {
    return `Your firm pays ${amount} from its own bank account into a bank account of the fund in ${currency}, with the reference ${firmPayment.reference}. The platform sends nothing. It finds the payment by the reference and the amount, which must both be exact.`;
  }
  if (status === "NotMaterial") {
    return "Not due: the error is not material.";
  }
  return firmPayment.amount === 0 ? "Nothing to pay." : "Due once the error is applied.";
}

export function FirmPayment({ error }: OfError) {
  const { money } = useMoney();
  const { firmPayment } = error;
  const amount = money(firmPayment.amount, error.currency);
  const sentence = paymentSentence(error, amount);
  return (
    <Section title="The firm's payment">
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Amount">{amount}</DetailItem>
            <DetailItem label="Reference">{firmPayment.reference}</DetailItem>
            {firmPayment.status in paymentStatusWords ? <DetailItem label="Status">{paymentStatusWords[firmPayment.status]}</DetailItem> : null}
            {firmPayment.receivedAt ? <DetailItem label="Received">{formatInstant(firmPayment.receivedAt)}</DetailItem> : null}
          </DetailGrid>
        </CardContent>
      </Card>
      {sentence ? <p className="text-sm">{sentence}</p> : null}
      {firmPayment.transactionId ? (
        <p className="text-sm"><Link to={`/transactions/${firmPayment.transactionId}`} className={recordLinkClass}>Transaction</Link></p>
      ) : null}
    </Section>
  );
}

/** Who proposed what and why, who approved it, and when it was applied. Nothing for a draft. */
export function Outcome({ error }: OfError) {
  const { proposal, approvedBy, approvedAt, appliedDay, appliedAt } = error;
  return proposal ? (
    <Section title="The outcome">
      <div className="flex flex-col gap-1 text-sm">
        <p>{`Proposed as ${outcomeWords[proposal.outcome] ?? proposal.outcome} by ${proposal.proposedBy.name}, ${formatInstant(proposal.proposedAt)}`}</p>
        <p className="break-words whitespace-pre-wrap">{proposal.reason}</p>
        {approvedBy && approvedAt ? <p>{`Approved by ${approvedBy.name}, ${formatInstant(approvedAt)}`}</p> : null}
        {appliedDay && appliedAt ? <p>{`Applied on ${appliedDay}, ${formatInstant(appliedAt)}`}</p> : null}
      </div>
    </Section>
  ) : null;
}

export function FollowUp({ error, action }: OfError & { action?: ReactNode }) {
  return (
    <Section title="The follow-up" actions={action}>
      <Card>
        <CardContent>
          <dl className="flex flex-col gap-4">
            <DetailItem label="Cause put right on">{error.correctedOn ?? "Not stated yet."}</DetailItem>
            <DetailItem label="What was done so that it does not happen again"><Written>{error.preventionSteps ?? "Not stated yet."}</Written></DetailItem>
          </dl>
        </CardContent>
      </Card>
      <Muted>Both are your firm's words for the Pricing Error Report. They change no figure.</Muted>
    </Section>
  );
}
