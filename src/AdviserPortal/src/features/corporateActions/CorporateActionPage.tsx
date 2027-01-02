import { useState } from "react";
import { Link, useParams } from "react-router";
import { DetailGrid, DetailItem, Messages, Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from "@/components/ui/dialog";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useAppSelector } from "@/app/hooks";
import {
  type CorporateAction,
  useApplyCorporateActionMutation,
  useCancelCorporateActionMutation,
  useGetCorporateActionEntitlementsQuery,
  useGetCorporateActionQuery,
  useApproveDividendEndMutation,
  usePayDividendInCashMutation,
  useProposeDividendEndMutation,
  useWithdrawDividendEndMutation,
} from "@/features/corporateActions/corporateActionsApi";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { formatMoney } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";
import {
  adviserScopeNote,
  applyNowConfirmation,
  approveEndSentence,
  conflictMessage,
  customersWait,
  dividendStatusLabel,
  electionLabel,
  entitlementLabel,
  fundWaits,
  payInCashSentence,
  perShare,
  proposeEndSentence,
  taxSourceLabel,
  kindLabel,
  originLabel,
  personName,
  ratioSentence,
  ratioText,
  statusLabel,
  corporateActionStatusTone,
  utcToday,
} from "@/features/corporateActions/corporateActionText";
import { roles } from "@/features/session/roles";
import { NoteDialog } from "@/features/statementLines/NoteDialog";
import { problemMessages, problemStatus } from "@/features/statementLines/statementLineLabels";
import { OwnerCell } from "@/features/managedFunds/fundOfRecord";
import { cn } from "cn";

function quantity(value: number | null) {
  return value == null ? "—" : String(value);
}

/** Runs a change of the corporate action and shows its refusal; after a 409 the action is read again. */
function useRun(id: string, onMessages: (messages: string[]) => void) {
  const { refetch } = useGetCorporateActionQuery(id);
  return async (request: () => Promise<unknown>) => {
    try {
      await request();
      onMessages([]);
    } catch (error: unknown) {
      if (problemStatus(error) === 409) {
        onMessages([conflictMessage]);
        void refetch();
        return;
      }
      const result = problemMessages(error);
      onMessages([...result.messages, ...Object.values(result.fields).flat()]);
    }
  };
}

/** D67: Edit, Cancel and Apply now of a hand-entered corporate action that is still Announced. */
function Actions({ action, onMessages }: { action: CorporateAction; onMessages: (messages: string[]) => void }) {
  const [cancel, cancelling] = useCancelCorporateActionMutation();
  const [apply, applying] = useApplyCorporateActionMutation();
  const [cancelOpen, setCancelOpen] = useState(false);
  const [applyOpen, setApplyOpen] = useState(false);
  const run = useRun(action.id, onMessages);

  return (
    <div className="flex flex-wrap gap-2">
      <Link to={`/corporate-actions/${action.id}/edit`} className={cn(buttonVariants({ variant: "outline", size: "sm" }))}>Edit</Link>
      <Button variant="outline" size="sm" onClick={() => setCancelOpen(true)}>Cancel</Button>
      {utcToday() >= action.exDate ? (
        // dividends D97: for a dividend "apply" fixes the entitlements and pays nothing.
        <Button size="sm" onClick={() => setApplyOpen(true)}>
          {action.kind === "Dividend" ? "Fix the entitlements now" : "Apply now"}
        </Button>
      ) : null}
      <NoteDialog
        open={cancelOpen}
        title="Cancel this corporate action"
        busy={cancelling.isLoading}
        onClose={() => setCancelOpen(false)}
        onConfirm={(note) => {
          setCancelOpen(false);
          void run(() => cancel({ id: action.id, rowVersion: action.rowVersion, note }).unwrap());
        }}
      />
      <Dialog open={applyOpen} onOpenChange={(next) => { if (!next) setApplyOpen(false); }}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>Apply now</DialogTitle>
            <DialogDescription>{applyNowConfirmation}</DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setApplyOpen(false)} disabled={applying.isLoading}>Cancel</Button>
            <Button disabled={applying.isLoading} onClick={() => {
              setApplyOpen(false);
              void run(() => apply({ id: action.id, rowVersion: action.rowVersion }).unwrap());
            }}>Apply</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </div>
  );
}

/** dividends D97: a TenantAdmin pays in cash a dividend whose accepted election delivered no shares. */
function PayInCash({ action, onMessages }: { action: CorporateAction; onMessages: (messages: string[]) => void }) {
  const [pay, paying] = usePayDividendInCashMutation();
  const [open, setOpen] = useState(false);
  const run = useRun(action.id, onMessages);

  return (
    <>
      <Button size="sm" variant="outline" onClick={() => setOpen(true)}>Pay in cash</Button>
      <NoteDialog
        open={open}
        title="Pay in cash"
        warning={payInCashSentence}
        busy={paying.isLoading}
        onClose={() => setOpen(false)}
        onConfirm={(note) => {
          setOpen(false);
          void run(() => pay({ id: action.id, rowVersion: action.rowVersion, note }).unwrap());
        }}
      />
    </>
  );
}

/** dividends D133: a TenantAdmin proposes to end a dividend that waits for a payment, and a second one approves it. */
function EndDividend({ action, onMessages }: { action: CorporateAction; onMessages: (messages: string[]) => void }) {
  const me = useAppSelector((state) => state.session.currentUser);
  const [propose, proposing] = useProposeDividendEndMutation();
  const [withdraw, withdrawing] = useWithdrawDividendEndMutation();
  const [approve, approving] = useApproveDividendEndMutation();
  const [asked, setAsked] = useState<"propose" | "approve" | null>(null);
  const run = useRun(action.id, onMessages);
  const { id, rowVersion, end } = action;
  const mayEnd = me?.role === roles.tenantAdmin;
  const waits = customersWait(action) || (action.fundPayments ?? []).some(fundWaits);

  if (!end) {
    return mayEnd && action.status === "Effective" && waits ? (
      <div>
        <Button size="sm" variant="outline" onClick={() => setAsked("propose")}>End this dividend</Button>
        <NoteDialog
          open={asked === "propose"}
          title="End this dividend"
          label="Why"
          warning={proposeEndSentence}
          busy={proposing.isLoading}
          onClose={() => setAsked(null)}
          onConfirm={(reason) => {
            setAsked(null);
            void run(() => propose({ id, rowVersion, reason }).unwrap());
          }}
        />
      </div>
    ) : null;
  }

  if (end.endedAt) {
    return (
      <Section title="End of this dividend">
        <p className="text-sm">
          {`${personName(end.approvedBy)} ended this dividend, ${formatInstant(end.endedAt)}. ${personName(end.proposedBy)} proposed it: ${end.reason}`}
        </p>
      </Section>
    );
  }

  const isMine = end.proposedBy?.id === me?.id;
  return (
    <Section title="End of this dividend">
      <p className="text-sm">{`${personName(end.proposedBy)} proposed to end this dividend, ${formatInstant(end.proposedAt)}: ${end.reason}`}</p>
      <Muted>A second TenantAdmin must approve it.</Muted>
      {mayEnd ? (
        <div className="flex flex-wrap gap-2">
          {isMine ? null : <Button size="sm" onClick={() => setAsked("approve")}>Approve the end</Button>}
          <Button
            size="sm" variant="outline" disabled={withdrawing.isLoading}
            onClick={() => void run(() => withdraw({ id, rowVersion }).unwrap())}
          >
            Withdraw the proposal
          </Button>
        </div>
      ) : null}
      <Dialog open={asked === "approve"} onOpenChange={(next) => { if (!next) setAsked(null); }}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>End this dividend?</DialogTitle>
            <DialogDescription>{approveEndSentence}</DialogDescription>
          </DialogHeader>
          <DialogFooter>
            <Button variant="outline" onClick={() => setAsked(null)} disabled={approving.isLoading}>Cancel</Button>
            <Button disabled={approving.isLoading} onClick={() => {
              setAsked(null);
              void run(() => approve({ id, rowVersion }).unwrap());
            }}>End the dividend</Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </Section>
  );
}

/** dividends D133: what each managed fund is owed and received, and what its income counted, which an end does not take back. */
function FundPayments({ action, money }: { action: CorporateAction; money: (value: number) => string }) {
  const currencies = useGetCurrenciesQuery();
  const places = currencies.data?.find((item) => item.code === "NZD")?.decimalPlaces;
  const nzd = (value: number) => formatMoney(value, "NZD", places);
  return (
    <Section title="Managed funds">
      {action.fundPayments!.map((item) => (
        <div key={item.managedFundId} className="flex flex-col gap-1 text-sm">
          <p><Link to={`/managed-funds/${item.managedFundId}`} className={recordLinkClass}>{item.managedFundName}</Link></p>
          {item.status === "NotApplied" ? (
            <p>Not paid</p>
          ) : (
            <>
              <p>{`Owed ${money(item.expectedAmount)}`}</p>
              <p>{item.receivedAmount == null ? "Not received yet" : `The custodian paid ${money(item.receivedAmount)}`}</p>
            </>
          )}
          {item.income ? (
            <p>
              {`Counted in the income of ${item.income.date}: ${nzd(item.income.amount)}, imputation credit ${
                nzd(item.income.imputationCredit)}, foreign tax credit ${nzd(item.income.foreignTaxCredit)}`}
            </p>
          ) : null}
          {item.income && item.status === "NotApplied" ? (
            <p className="text-status-attention-foreground">
              This stays in the income of the fund and in its tax. Take it to the fund's tax adviser.
            </p>
          ) : null}
        </div>
      ))}
    </Section>
  );
}

/** dividends D95: the terms, the payment and the election of a dividend. */
function DividendBlock({ action, places }: { action: CorporateAction; places?: number }) {
  const terms = action.dividend!;
  const payment = action.payment;
  const election = action.election;
  const money = (value: number) => formatMoney(value, terms.currency, places);
  return (
    <>
      <DetailGrid>
        <DetailItem label="Amount per share">{`${perShare(terms.amountPerShare)} ${terms.currency}`}</DetailItem>
        <DetailItem label="Company">{taxSourceLabel(terms.taxSource)}</DetailItem>
        {terms.taxSource === "NewZealand" ? (
          <DetailItem label="Imputation credit per share">{`${perShare(terms.imputationCreditPerShare)} ${terms.currency}`}</DetailItem>
        ) : (
          <DetailItem label="Foreign tax rate">{`${terms.foreignTaxRatePercent} %`}</DetailItem>
        )}
        <DetailItem label="Plan price">{terms.reinvestmentPrice == null ? "No reinvestment plan" : money(terms.reinvestmentPrice)}</DetailItem>
      </DetailGrid>
      {payment ? (
        <Section title="Payment">
          <p className="text-sm">{`Customers are owed ${money(payment.expectedAmount)}`}</p>
          <p className="text-sm">
            {payment.receivedAmount != null ? `The custodian paid ${money(payment.receivedAmount)}`
              : action.end?.endedAt ? "No payment is expected any more." : "Not received yet"}
          </p>
          {payment.difference != null && payment.difference !== 0 ? (
            <p className="text-sm text-status-attention-foreground">{`Difference ${money(payment.difference)}`}</p>
          ) : null}
          {payment.statementLineId ? (
            <Link to={`/statement-lines/${payment.statementLineId}`} className={recordLinkClass}>Statement line</Link>
          ) : null}
        </Section>
      ) : null}
      {action.fundPayments?.length ? <FundPayments action={action} money={money} /> : null}
      {election && election.status !== "None" ? (
        <Section title="Reinvestment">
          <p className="text-sm">{electionLabel(election.status, election.reason)}</p>
          {election.quantity != null ? <p className="text-sm">{`${election.quantity} shares take part`}</p> : null}
          {election.sharesReceived != null ? <p className="text-sm">{`${election.sharesReceived} shares received`}</p> : null}
          {election.note ? <p className="text-sm">{`${personName(election.releasedBy)}: ${election.note}`}</p> : null}
        </Section>
      ) : null}
    </>
  );
}

/** D65: one corporate action, its ratio as a sentence, who did what, and the entitlements. */
export function CorporateActionPage() {
  const { id } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const { data, error } = useGetCorporateActionQuery(id ?? "", { skip: !id });
  const entitlements = useGetCorporateActionEntitlementsQuery(id ?? "", { skip: !id });
  const [messages, setMessages] = useState<string[]>([]);
  const currencies = useGetCurrenciesQuery();
  const isDividend = data?.kind === "Dividend";
  const places = currencies.data?.find((item) => item.code === data?.dividend?.currency)?.decimalPlaces;
  const money = (value: number | null | undefined, currency: string | null | undefined) =>
    value == null || !currency ? "—" : formatMoney(value, currency, currencies.data?.find((item) => item.code === currency)?.decimalPlaces);
  const waitsForShares = isDividend && data?.status === "Effective" && data.payment?.receivedAmount != null
    && data.election?.status === "Accepted" && data.election.sharesReceived == null;

  return (
    <Page className="max-w-3xl">
      <PageHeading title="Corporate action" />
      {problemStatus(error) === 404 ? <Muted>Not found</Muted> : null}
      {data ? (
        <Card>
          <CardContent className="flex flex-col gap-4">
            <Messages messages={messages} />
            <DetailGrid>
              <DetailItem label="Instrument">{`${data.instrument.symbol} · ${data.instrument.name}`}</DetailItem>
              <DetailItem label="Kind">{kindLabel(data.kind)}</DetailItem>
              {isDividend ? null : <DetailItem label="Ratio">{ratioText(data)}</DetailItem>}
              <DetailItem label="Status">
                <StatusBadge
                  status={isDividend ? dividendStatusLabel(data.status, data.payment?.paidAt) : statusLabel(data.status)}
                  tone={corporateActionStatusTone(data.status)}
                />
              </DetailItem>
              <DetailItem label="Ex-date">{data.exDate}</DetailItem>
              <DetailItem label="Record date">{data.recordDate ?? "—"}</DetailItem>
              <DetailItem label="Payment date">{data.paymentDate ?? "—"}</DetailItem>
              <DetailItem label="Source">{originLabel(data.origin)}</DetailItem>
              <DetailItem label="Entered by">{personName(data.createdBy)}</DetailItem>
              {data.effectiveAt ? <DetailItem label="Applied by">{personName(data.effectiveBy)}</DetailItem> : null}
              {data.cancelledAt ? <DetailItem label="Cancelled by">{personName(data.cancelledBy)}</DetailItem> : null}
              {data.cancelNote && !data.end?.endedAt ? <DetailItem label="Cancel note">{data.cancelNote}</DetailItem> : null}
              {data.memo ? <DetailItem label="Memo">{data.memo}</DetailItem> : null}
            </DetailGrid>
            {isDividend ? <DividendBlock action={data} places={places} /> : <p>{ratioSentence(data.kind, data.ratioNew ?? 0, data.ratioHeld ?? 0)}</p>}
            {isDividend ? <EndDividend action={data} onMessages={setMessages} /> : null}
            {role === roles.tenantAdmin && waitsForShares ? <PayInCash action={data} onMessages={setMessages} /> : null}
            {role === roles.tenantAdmin && data.origin === "Manual" && data.status === "Announced" ? (
              <Actions action={data} onMessages={setMessages} />
            ) : null}
            <Section title="Accounts">
              {role === roles.adviser ? <Muted>{adviserScopeNote}</Muted> : null}
              <Table aria-label="Entitlements">
                <TableHeader>
                  <TableRow>
                    <TableHead>Customer</TableHead>
                    <TableHead>Account</TableHead>
                    {isDividend ? (
                      <>
                        <TableHead numeric>Shares</TableHead>
                        <TableHead numeric>Gross</TableHead>
                        <TableHead numeric>Foreign tax</TableHead>
                        <TableHead numeric>Net</TableHead>
                      </>
                    ) : (
                      <>
                        <TableHead numeric>Before</TableHead>
                        <TableHead numeric>After</TableHead>
                      </>
                    )}
                    <TableHead>Status</TableHead>
                    <TableHead>Transaction</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {(entitlements.data?.items ?? []).map((row) => (
                    <TableRow key={row.accountId}>
                      <TableCell>
                        <OwnerCell row={row} customer={() => row.customerName} />
                      </TableCell>
                      <TableCell>
                        <Link to={`/accounts/${row.accountId}`} className={recordLinkClass}>{row.accountName}</Link>
                      </TableCell>
                      {isDividend ? (
                        <>
                          <TableCell numeric>{quantity(row.entitledQuantity ?? null)}</TableCell>
                          <TableCell numeric>{money(row.grossAmount, row.currency)}</TableCell>
                          <TableCell numeric>{money(row.foreignTax, row.currency)}</TableCell>
                          <TableCell numeric>
                            <p>{money(row.netAmount, row.netCurrency)}</p>
                            {row.reinvestedQuantity != null ? <p className="text-xs">{`${row.reinvestedQuantity} new shares`}</p> : null}
                          </TableCell>
                        </>
                      ) : (
                        <>
                          <TableCell numeric>{quantity(row.quantityBefore)}</TableCell>
                          <TableCell numeric>{quantity(row.quantityAfter)}</TableCell>
                        </>
                      )}
                      <TableCell>{entitlementLabel(row.status, row.reason)}</TableCell>
                      <TableCell>
                        {row.transactionId ? (
                          <Link to={`/transactions/${row.transactionId}`} className={recordLinkClass}>View</Link>
                        ) : "—"}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </Section>
          </CardContent>
        </Card>
      ) : null}
    </Page>
  );
}
