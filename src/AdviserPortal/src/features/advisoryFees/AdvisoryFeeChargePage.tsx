import { useState } from "react";
import { Link, useParams } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { DetailGrid, DetailItem, Messages, Muted, Page, PageHeading, recordLinkClass, Section, StatusBadge } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { useGetAccountQuery } from "@/features/accounts/accountsApi";
import { AdvisoryFeeDays } from "@/features/advisoryFees/AdvisoryFeeDays";
import {
  type AdvisoryFeeWaiver,
  useGetAdvisoryFeeChargeQuery,
  useWaiveAdvisoryFeeChargeMutation,
} from "@/features/advisoryFees/advisoryFeesApi";
import { chargeStatus, chargeStatusTone } from "@/features/advisoryFees/chargeStatus";
import { isNotFound } from "@/features/advisoryFees/problems";
import { WaiveChargeDialog } from "@/features/advisoryFees/WaiveChargeDialog";
import { problemErrors } from "@/features/fees/scheduleDraft";
import { problemCode, staleRowVersion } from "@/shared/api/problem";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { canReadAdvisoryFeeRuns, canWaiveAdvisoryFee } from "@/features/session/roles";
import { formatMoney } from "@/shared/format/money";
import { formatInstant } from "@/shared/time/instant";

/** FA23: "Waived 64.38 NZD on 2027-05-04 14:10 by Tina Admin: Hardship, agreed with the client". */
function waiverLine(waiver: AdvisoryFeeWaiver, money: (value: number) => string) {
  const by = waiver.waivedBy ? ` by ${waiver.waivedBy.name}` : "";
  const note = waiver.note ? `: ${waiver.note}` : "";
  return `Waived ${money(waiver.amount)} on ${formatInstant(waiver.waivedAt)}${by}${note}`;
}

/** FA23: `/accounts/:id/advisory-fee/charges/:chargeId`, one advisory fee charge. */
export function AdvisoryFeeChargePage() {
  const { id = "", chargeId = "" } = useParams();
  const role = useAppSelector((state) => state.session.currentUser?.role);
  const account = useGetAccountQuery(id, { skip: !id });
  const charge = useGetAdvisoryFeeChargeQuery({ accountId: id, chargeId }, { skip: !id || !chargeId });
  const currencies = useGetCurrenciesQuery();
  const [waive, waiving] = useWaiveAdvisoryFeeChargeMutation();
  const [dialogOpen, setDialogOpen] = useState(false);
  const [dialogKey, setDialogKey] = useState(0);
  const [noteErrors, setNoteErrors] = useState<string[]>([]);
  const [messages, setMessages] = useState<string[]>([]);

  function closeDialog() {
    setDialogOpen(false);
    setNoteErrors([]);
    setDialogKey((key) => key + 1);
  }

  /** FA24, FA25: the rowVersion of the item the page holds; a 204 reads the charge and the account again. */
  async function onWaive(note: string) {
    if (!charge.data) {
      return;
    }
    setNoteErrors([]);
    setMessages([]);
    try {
      await waive({ accountId: id, chargeId, body: { note, rowVersion: charge.data.rowVersion } }).unwrap();
      closeDialog();
    } catch (error: unknown) {
      if (problemCode(error) === staleRowVersion) {
        closeDialog();
        setMessages(["This charge changed. Check it and try again."]);
        void charge.refetch();
        return;
      }
      const problems = problemErrors(error);
      const data = (error as { data?: { errors?: Record<string, string[]> } }).data;
      const atNote = Object.entries(data?.errors ?? {})
        .filter(([key]) => key.toLowerCase() === "note")
        .flatMap(([, value]) => value);
      if (atNote.length > 0) {
        setNoteErrors(atNote);
        return;
      }
      closeDialog();
      const others = Object.entries(data?.errors ?? {}).flatMap(([, value]) => value);
      setMessages(others.length > 0 ? others : problems.general);
      void charge.refetch();
    }
  }

  if (isNotFound(charge.error) || isNotFound(account.error)) {
    return <Muted>Not found</Muted>;
  }
  if (!charge.data) {
    return <Muted>Loading…</Muted>;
  }
  const data = charge.data;
  const places = currencies.data?.find((item) => item.code === data.currency)?.decimalPlaces;
  const money = (value: number) => formatMoney(value, data.currency, places);
  const collections = data.collections ?? [];

  return (
    <Page>
      <PageHeading
        title="Advisory fee charge"
        actions={
          canWaiveAdvisoryFee(role) && data.unpaidAmount > 0 ? (
            <Button type="button" variant="outline" size="sm" onClick={() => setDialogOpen(true)}>
              Waive
            </Button>
          ) : null
        }
        description={
          <Link to={`/accounts/${id}/advisory-fee`} className={recordLinkClass}>
            {account.data ? `${account.data.name}: advisory fee` : "Advisory fee"}
          </Link>
        }
      />
      <Messages messages={messages} />
      <WaiveChargeDialog
        key={dialogKey}
        open={dialogOpen}
        amount={money(data.unpaidAmount)}
        noteErrors={noteErrors}
        busy={waiving.isLoading}
        onConfirm={(note) => void onWaive(note)}
        onClose={closeDialog}
      />
      <Card>
        <CardContent className="flex flex-col gap-3">
          <DetailGrid>
            <DetailItem label="Period">{`${data.periodFrom} to ${data.periodTo} (${data.days} days)`}</DetailItem>
            <DetailItem label="Average value">{money(data.averageValue)}</DetailItem>
            <DetailItem label="Accrued">{data.accruedAmount.toFixed(8)}</DetailItem>
            <DetailItem label="Charge">{money(data.amount)}</DetailItem>
            <DetailItem label="Collected">{money(data.collectedAmount)}</DetailItem>
            <DetailItem label="Waived">{money(data.waivedAmount)}</DetailItem>
            <DetailItem label="Unpaid">
              <span className={data.unpaidAmount > 0 ? "text-destructive font-medium" : undefined}>
                {money(data.unpaidAmount)}
              </span>
            </DetailItem>
            <DetailItem label="Status">
              <StatusBadge status={chargeStatus(data)} tone={chargeStatusTone(chargeStatus(data))} />
            </DetailItem>
            <DetailItem label="Charged at">{formatInstant(data.chargedAt)}</DetailItem>
            {canReadAdvisoryFeeRuns(role) ? (
              <DetailItem label="Run">
                <Link to={`/fees/advisory-runs/${data.runId}`} className={recordLinkClass}>
                  Advisory fee run
                </Link>
              </DetailItem>
            ) : null}
          </DetailGrid>
          {data.waiver ? <p className="text-sm">{waiverLine(data.waiver, money)}</p> : null}
        </CardContent>
      </Card>
      <Section title="Collections">
        {collections.length === 0 ? (
          <Muted>Nothing collected yet.</Muted>
        ) : (
          <Card className="gap-0 py-0">
            <CardContent className="px-0">
              <Table aria-label="Collections">
                <TableHeader>
                  <TableRow>
                    <TableHead>Booked at</TableHead>
                    <TableHead numeric>Amount</TableHead>
                    <TableHead>
                      <span className="sr-only">Transaction</span>
                    </TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {[...collections]
                    .sort((a, b) => a.bookedAt.localeCompare(b.bookedAt))
                    .map((collection) => (
                      <TableRow key={collection.transactionId}>
                        <TableCell>{formatInstant(collection.bookedAt)}</TableCell>
                        <TableCell numeric>{money(collection.amount)}</TableCell>
                        <TableCell>
                          <Link to={`/transactions/${collection.transactionId}`} className={recordLinkClass}>
                            View the transaction
                          </Link>
                        </TableCell>
                      </TableRow>
                    ))}
                </TableBody>
              </Table>
            </CardContent>
          </Card>
        )}
      </Section>
      <Section title="Days of this charge">
        <AdvisoryFeeDays accountId={id} currency={data.currency} decimalPlaces={places} chargeId={data.id} />
      </Section>
    </Page>
  );
}
