import { Link, useParams } from "react-router";
import { shortDay } from "@/features/orders/orderLabels";
import { DetailGrid, DetailItem, MaybeLink, Muted, Page, PageHeading, RecordId, recordLinkClass, Section } from "@/components/portal";
import { Badge } from "@/components/ui/badge";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { useAppSelector } from "@/app/hooks";
import { canAccessFees, canAccessOrders, isComplianceOfficer, roles } from "@/features/session/roles";
import { TradeDocumentsList } from "@/features/reports/TradeDocuments";
import {
  adjustmentReasonLabel,
  canReverse,
  ReverseTransactionButton,
  sourceLabel,
  transactionTypeLabel,
} from "@/features/transactions/ReverseTransactionButton";
import { CorporateActionPostingBlock } from "@/features/corporateActions/CorporateActionPostingBlock";
import { DividendPostingBlock } from "@/features/corporateActions/DividendPostingBlock";
import { EnteredInterestBlock } from "@/features/interest/EnteredInterestBlock";
import { InterestPostingBlock } from "@/features/interest/InterestPostingBlock";
import { AdvisoryFeeCollectionBlock } from "@/features/advisoryFees/AdvisoryFeeCollectionBlock";
import { FundChargeBlock } from "@/features/fundCharges/FundChargeBlock";
import { feeKindWords } from "@/features/fundCharges/fundChargeText";
import { useGetTransactionQuery, type Transaction } from "@/features/transactions/transactionsApi";
import { isBookedInClosedPeriod } from "@/features/periodClose/closedPeriod";
import { useClosedThrough } from "@/features/periodClose/useClosedThrough";
import { formatAmount, formatMoney } from "@/shared/format/money";
import { outsideDateOf, outsideDayEndText, type OutsideDateItem } from "@/features/transactions/outsideDate";
import { OwnerCell } from "@/features/managedFunds/fundOfRecord";
import { PricingErrorCompensationBlock, PricingErrorPaymentBlock } from "@/features/pricingErrors/PricingErrorBlocks";
import { FundTaxBlock, FundTaxPaymentBlock } from "@/features/fundTax/FundTaxTransactionBlocks";
import { UnitDealingBlock } from "@/features/unitDealing/UnitDealingBlock";
import { formatInstant } from "@/shared/time/instant";

/**
 * backdated-entries D115: the legs a ledger replay caused by this Transaction restated. The subject names the flow
 * (adviser-portal-outside-date OD7).
 */
function laterSalesSentence(item: Pick<Transaction, "type" | "execution" | "inKindTransfer">, restatedLegs: number) {
  const subject =
    item.type === "Reversal"
      ? "This reversal"
      : item.execution
        ? "This trade"
        : item.inKindTransfer
          ? "This transfer"
          : "This entry";
  return `${subject} changed the cost of ${restatedLegs} later ${restatedLegs === 1 ? "sale" : "sales"}.`;
}

/**
 * adviser-portal-outside-date OD4, OD5: when the Transaction is booked. One booked on its outside date shows that date
 * with "UTC", the end of the day in local time and that the platform booked it after the day had ended.
 */
function BookedAtLine({ item }: { item: OutsideDateItem }) {
  const outside = outsideDateOf(item);
  if (!outside) {
    return <p className="text-sm">{`Booked at ${formatInstant(item.bookedAt)}`}</p>;
  }
  return (
    <div className="flex flex-col gap-0.5">
      <p className="text-sm">{`Booked at ${outside.date} UTC`}</p>
      <p className="text-muted-foreground text-sm">
        {`The end of the ${outside.dateName}: ${outsideDayEndText(outside.date)}. The platform booked this from ${outside.record} after that day had ended.`}
      </p>
    </div>
  );
}

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

export function TransactionDetailPage() {
  const { id } = useParams();
  const { data, error } = useGetTransactionQuery(id ?? "", { skip: !id });
  const role = useAppSelector((state) => state.session.currentUser?.role);
  // adviser-portal-compliance-officer-accounts CO5: a ComplianceOfficer reads the Transaction with no Reverse and no
  // trade documents, which are reports; a link to a page the role cannot open is text (CR2).
  const officer = isComplianceOfficer(role);
  // adviser-portal-period-close CL15: the page reads the Tenant item again when it opens.
  const { closedThrough } = useClosedThrough(true);
  const currencies = useGetCurrenciesQuery();
  const places = (code: string) => currencies.data?.find((item) => item.code === code)?.decimalPlaces;

  return (
    <Page className="max-w-2xl">
      <PageHeading title="Transaction" />
      {isNotFound(error) ? <Muted>Not found</Muted> : null}
      {!data && !isNotFound(error) ? <Muted>Loading…</Muted> : null}
      {data ? (
        <Card>
          <CardContent className="flex flex-col items-start gap-3">
            <Badge variant="secondary">{transactionTypeLabel(data)}</Badge>
            {data.source ? <p className="text-muted-foreground text-sm">{`Source: ${sourceLabel(data.source.kind)}`}</p> : null}
            <BookedAtLine item={data} />
            {data.source?.kind === "BankFeed" && data.source.id && role === roles.tenantAdmin ? (
              <Link to={`/statement-lines/${data.source.id}`} className={recordLinkClass}>
                Statement line
              </Link>
            ) : null}
            {data.source?.kind === "AdvisoryFeeRun" && data.source.id && role === roles.tenantAdmin ? (
              // adviser-portal-advisory-fees FA27: advisory-fee-runs.read is a TenantAdmin's.
              <Link to={`/fees/advisory-runs/${data.source.id}`} className={recordLinkClass}>
                Advisory fee run
              </Link>
            ) : null}
            {data.source?.kind === "Migration" && data.source.id && role === roles.tenantAdmin ? (
              // migration-batches D85.
              <Link to={`/migration-batches/${data.source.id}`} className={recordLinkClass}>
                Migration batch
              </Link>
            ) : null}
            {data.source?.kind === "AdjustmentRequest" && data.source.id && role === roles.tenantAdmin ? (
              // adjustment-review D106.
              <Link to={`/adjustments/${data.source.id}`} className={recordLinkClass}>
                Adjustment request
              </Link>
            ) : null}
            {data.source?.kind === "InKindTransfer" && data.source.id ? (
              // in-kind-transfers D93.
              <Link to={`/transfers/${data.source.id}`} className={recordLinkClass}>
                In-kind transfer
              </Link>
            ) : null}
            {data.inKindTransfer ? (
              <Section title="Transfer">
                <DetailGrid>
                  <DetailItem label="Counterparty">{`${data.inKindTransfer.counterpartyName} ${data.inKindTransfer.counterpartyAccount}`}</DetailItem>
                  <DetailItem label="Owner">{`Owner changes: ${data.inKindTransfer.changesBeneficialOwner ? "yes" : "no"}`}</DetailItem>
                  <DetailItem label="Acquired on">{data.inKindTransfer.acquiredOn ?? "—"}</DetailItem>
                  <DetailItem label="Settlement date">{data.inKindTransfer.settlementDate}</DetailItem>
                  <DetailItem label="Custodian's reference">{data.inKindTransfer.custodianReference ?? "—"}</DetailItem>
                </DetailGrid>
              </Section>
            ) : null}
            {data.migration ? (
              <p className="text-sm">{`From ${data.migration.previousProvider}, balances as at ${data.migration.asOfDate}`}</p>
            ) : null}
            {data.source?.kind === "Payment" && data.source.id ? (
              <Link to={`/withdrawals/${data.source.id}`} className={recordLinkClass}>
                Withdrawal
              </Link>
            ) : null}
            {data.source?.kind === "AccountClosure" && data.cash[0] ? (
              // D57: the write-off of an account closure links to the account it closed.
              <Link to={`/accounts/${data.cash[0].accountId}`} className={recordLinkClass}>
                Account closure
              </Link>
            ) : null}
            {data.payment ? (
              <Section title="Payment">
                <DetailGrid>
                  <DetailItem label="Value date">{data.payment.valueDate}</DetailItem>
                  <DetailItem label="Reference">{data.payment.reference ?? "—"}</DetailItem>
                  <DetailItem label="Payee">{data.payment.payeeName ?? "—"}</DetailItem>
                  <DetailItem label="Payee account">{data.payment.payeeAccount ?? "—"}</DetailItem>
                </DetailGrid>
              </Section>
            ) : null}
            {data.bankReceipt ? (
              <Section title="Bank receipt">
                <DetailGrid>
                  <DetailItem label="Value date">{data.bankReceipt.valueDate}</DetailItem>
                  <DetailItem label="Reference">{data.bankReceipt.reference ?? "—"}</DetailItem>
                  <DetailItem label="Payer">{data.bankReceipt.payerName ?? "—"}</DetailItem>
                  <DetailItem label="Payer account">{data.bankReceipt.payerAccount ?? "—"}</DetailItem>
                </DetailGrid>
              </Section>
            ) : null}
            {data.execution ? (
              // D74: the broker's execution behind an order fill.
              <Section title="Trade">
                <DetailGrid>
                  <DetailItem label="Price">{data.execution.price}</DetailItem>
                  <DetailItem label="Trade date">{data.execution.tradeDate}</DetailItem>
                  <DetailItem label="Settlement date">
                    {`${data.execution.settlementDate} (${
                      data.execution.settledAt ? `Settled ${shortDay(data.execution.settlementDate)}` : "Not settled yet"
                    })`}
                  </DetailItem>
                  <DetailItem label="Contract note">{data.execution.brokerReference ?? "—"}</DetailItem>
                  {data.execution.brokenAt ? (
                    // trade-settlement D77.
                    <DetailItem label="Broken">{`Cancelled by the broker ${shortDay(data.execution.brokenAt)}`}</DetailItem>
                  ) : null}
                  {!officer && (data.execution.documents?.confirmation || data.execution.documents?.cancellation) ? (
                    // adviser-portal-reports D127.
                    <DetailItem label="Documents">
                      <TradeDocumentsList documents={data.execution.documents} tenantAdmin={role === roles.tenantAdmin} />
                    </DetailItem>
                  ) : null}
                </DetailGrid>
                <MaybeLink to={`/orders/${data.execution.orderId}`} may={canAccessOrders(role)}>
                  View the order
                </MaybeLink>
              </Section>
            ) : null}
            {data.interest ? <InterestPostingBlock transaction={data} /> : null}
            {data.unitDealing ? (
              // A compensation in units has no cash leg: the currency of the price is that of the cost of the unit.
              <UnitDealingBlock
                deal={data.unitDealing} currency={data.cash[0]?.currency ?? data.security[0]?.costCurrency}
                isCompensation={Boolean(data.pricingErrorCompensation)} isTax={Boolean(data.fundTax)}
              />
            ) : null}
            {data.fundTax ? <FundTaxBlock tax={data.fundTax} accountId={(data.security[0] ?? data.cash[0])?.accountId} /> : null}
            {data.fundTaxPayment ? <FundTaxPaymentBlock payment={data.fundTaxPayment} type={data.type} /> : null}
            {data.pricingErrorCompensation ? <PricingErrorCompensationBlock compensation={data.pricingErrorCompensation} type={data.type} /> : null}
            {data.pricingErrorPayment ? <PricingErrorPaymentBlock payment={data.pricingErrorPayment} /> : null}
            {data.advisoryFee ? <AdvisoryFeeCollectionBlock transaction={data} places={places} /> : null}
            {data.fundCharge ? <FundChargeBlock charge={data.fundCharge} /> : null}
            {/* external-income D113: a hand Interest with tax has no interest detail. */}
            {!data.interest && data.type === "Interest" && data.cash.some((leg) => leg.role === "Tax")
              ? <EnteredInterestBlock transaction={data} />
              : null}
            {data.corporateAction ? <CorporateActionPostingBlock detail={data.corporateAction} /> : null}
            {data.dividend ? <DividendPostingBlock transaction={data} /> : null}
            {data.adjustment ? (
              <p className="text-muted-foreground text-sm">{`Reason: ${adjustmentReasonLabel(data.adjustment.reason)}`}</p>
            ) : null}
            {data.ledgerReplay ? (
              // backdated-entries D115.
              <p className="text-muted-foreground text-sm">{laterSalesSentence(data, data.ledgerReplay.restatedLegs)}</p>
            ) : null}
            {!officer && canReverse(data) ? (
              isBookedInClosedPeriod(data.bookedAt, closedThrough) ? (
                // adviser-portal-period-close CL13.
                <div className="flex flex-col items-start gap-1">
                  <p className="text-muted-foreground text-sm">
                    {`Booked in a period that is closed through ${closedThrough} UTC, so it cannot be reversed. Enter the correction as a new transaction.`}
                  </p>
                  {role === roles.tenantAdmin ? (
                    <Link to="/period-close" className={recordLinkClass}>
                      Period close
                    </Link>
                  ) : null}
                </div>
              ) : (
                <ReverseTransactionButton id={data.id} />
              )
            ) : null}
            {data.cash.length > 0 ? (
              <Table aria-label="Cash legs">
                <TableHeader>
                  <TableRow>
                    <TableHead>Account</TableHead>
                    <TableHead>Customer</TableHead>
                    <TableHead>Role</TableHead>
                    <TableHead numeric>Amount</TableHead>
                    <TableHead>Currency</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.cash.map((leg, index) => (
                    <TableRow key={`${leg.accountId}-${leg.role}-${index}`}>
                      <TableCell>
                        <Link to={`/accounts/${leg.accountId}`} className={recordLinkClass}>
                          {leg.accountName}
                        </Link>
                      </TableCell>
                      <TableCell>
                        <OwnerCell row={leg} customer={(customerId) => (
                          <Link to={`/customers/${customerId}`} className={recordLinkClass}>
                            {leg.customerName}
                          </Link>
                        )} />
                      </TableCell>
                      <TableCell>{leg.role}</TableCell>
                      <TableCell numeric>
                        <p>{formatAmount(leg.amount, places(leg.currency))}</p>
                        {leg.fee && data.advisoryFee ? (
                          // FA27: the line of an advisory fee collection, with no schedule link.
                          <p className="text-muted-foreground text-xs">
                            {`Advisory fee ${formatMoney(leg.fee.amount, leg.fee.currency, places(leg.fee.currency))}. Average value of the period ${formatMoney(leg.fee.basisAmount, leg.fee.currency, places(leg.fee.currency))}.`}
                          </p>
                        ) : leg.fee ? (
                          <p className="text-muted-foreground text-xs">
                            {`${feeKindWords[leg.fee.kind] ?? leg.fee.kind} ${formatMoney(leg.fee.amount, leg.fee.currency, places(leg.fee.currency))} on ${formatMoney(leg.fee.basisAmount, leg.fee.currency, places(leg.fee.currency))}`}
                            {leg.fee.scheduleId ? (
                              <>
                                {" "}
                                <MaybeLink to={`/fees/trade/${leg.fee.scheduleId}`} may={canAccessFees(role)}>
                                  View schedule
                                </MaybeLink>
                              </>
                            ) : null}
                          </p>
                        ) : null}
                      </TableCell>
                      <TableCell>{leg.currency}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            ) : null}
            {data.security.length > 0 ? (
              // backdated-entries D114: the security legs, with the posted cost of a restated one.
              <Table aria-label="Security legs">
                <TableHeader>
                  <TableRow>
                    <TableHead>Account</TableHead>
                    <TableHead>Customer</TableHead>
                    <TableHead>Instrument</TableHead>
                    <TableHead numeric>Quantity</TableHead>
                    <TableHead numeric>Cost</TableHead>
                    <TableHead>Currency</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {data.security.map((leg, index) => (
                    <TableRow key={`${leg.accountId}-${leg.instrumentId}-${index}`}>
                      <TableCell>
                        <Link to={`/accounts/${leg.accountId}`} className={recordLinkClass}>
                          {leg.accountName}
                        </Link>
                      </TableCell>
                      <TableCell>
                        <OwnerCell row={leg} customer={(customerId) => (
                          <Link to={`/customers/${customerId}`} className={recordLinkClass}>
                            {leg.customerName}
                          </Link>
                        )} />
                      </TableCell>
                      <TableCell>
                        <p>{leg.symbol}</p>
                        <p className="text-muted-foreground text-xs">{leg.instrumentName}</p>
                      </TableCell>
                      <TableCell numeric>{leg.quantity}</TableCell>
                      <TableCell numeric>
                        <p>{formatAmount(leg.cost, 2)}</p>
                        {leg.restated ? (
                          <p className="text-muted-foreground text-xs">
                            {`Cost restated. Posted as ${formatAmount(Math.abs(leg.restated.postedCost), 2)}.`}
                          </p>
                        ) : null}
                        {role === roles.tenantAdmin && (leg.restated || data.ledgerReplay) ? (
                          // adviser-portal-ledger-check LC17: the records of the holding; the item names no record.
                          <Link
                            to={`/ledger-replays?accountId=${leg.accountId}&instrumentId=${leg.instrumentId}`}
                            className={`${recordLinkClass} text-xs`}
                          >
                            Ledger replay records
                          </Link>
                        ) : null}
                      </TableCell>
                      <TableCell>{leg.costCurrency}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            ) : null}
            {/* names-not-ids Decision 1: the record's own id, on its own page, labelled. */}
            <DetailGrid>
              <DetailItem label="Id">
                <RecordId id={data.id} />
              </DetailItem>
            </DetailGrid>
          </CardContent>
        </Card>
      ) : null}
    </Page>
  );
}
