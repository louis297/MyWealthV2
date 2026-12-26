import { type FormEvent, useEffect, useState } from "react";
import { Link, useNavigate, useParams } from "react-router";
import { cn } from "cn";
import { FormActions, Messages, Muted, Page, PageHeading, SegmentedField, SelectField, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent, CardFooter } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { useLazyGetCustomerAdviceRecordsQuery } from "@/features/advice/adviceRecordsApi";
import { recordName } from "@/features/advice/recordWrite";
import { Hint } from "@/features/dueDiligence/formFields";
import { useGetAccountHoldingsQuery, useGetAccountQuery } from "@/features/accounts/accountsApi";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { useGetInstrumentsQuery } from "@/features/instruments/instrumentsApi";
import { InstrumentField, type InstrumentRow } from "@/features/orders/InstrumentField";
import { AccountCard, CashCard, HoldingsCard } from "@/features/orders/OrderAccountColumn";
import { shortDay } from "@/features/orders/orderLabels";
import { type OrderPreview, useLazyPreviewOrderQuery, usePlaceOrderMutation } from "@/features/orders/ordersApi";
import { problemMessages } from "@/features/statementLines/statementLineLabels";
import { useDebouncedValue } from "@/shared/hooks/useDebouncedValue";
import { formatAmount, formatMoney } from "@/shared/format/money";
import { unpaidFeeFormLine } from "@/features/advisoryFees/advisoryFeeText";

function FieldError({ messages }: { messages?: string[] }) {
  return messages?.length ? <p className="text-sm text-destructive">{messages.join(" ")}</p> : null;
}

/** D70: what the order is expected to cost or bring, from the preview. A fund account pays no trade fee, so `withFee` is
 * false for it (adviser-portal-managed-funds FU37). */
export function previewSentence(side: string, preview: OrderPreview, places: number | undefined, withFee = true) {
  const money = (value: number) => formatMoney(value, preview.currency, places ?? 2);
  return side === "Buy"
    ? `About ${money(preview.estimatedGross)} at the last price ${formatAmount(preview.referencePrice, 2)} (${shortDay(preview.referencePriceDate)})${withFee ? `, plus about ${money(preview.estimatedFee)} in fees` : ""}. At most ${money(preview.maximumCost ?? preview.maximumGross + preview.maximumFee)} is reserved until the order is filled. Available ${money(preview.availableCash)}.`
    : `About ${money(preview.estimatedGross)}${withFee ? " before fees" : ""}. ${preview.availableQuantity ?? 0} available to sell.`;
}

/** D70: the price the broker will not go beyond. */
export function limitSentence(side: string, preview: OrderPreview) {
  return `The broker fills at the market price, not ${side === "Buy" ? "above" : "below"} ${formatAmount(preview.priceLimit, 2)}.`;
}

const sides = [{ value: "Buy", label: "Buy" }, { value: "Sell", label: "Sell" }];

/** D70: place a market order on a Custodial account. No price and no booked-at input. */
export function PlaceOrderPage() {
  const { id: accountId = "" } = useParams();
  const navigate = useNavigate();
  const [idempotencyKey] = useState(() => crypto.randomUUID());
  const account = useGetAccountQuery(accountId, { skip: !accountId });
  const holdings = useGetAccountHoldingsQuery(accountId, { skip: !accountId });
  const instruments = useGetInstrumentsQuery();
  const currencies = useGetCurrenciesQuery();
  const [previewOrder] = useLazyPreviewOrderQuery();
  const [place, { isLoading }] = usePlaceOrderMutation();
  const [side, setSide] = useState("Buy");
  const [search, setSearch] = useState("");
  const [instrumentId, setInstrumentId] = useState("");
  const [quantity, setQuantity] = useState("");
  const [memo, setMemo] = useState("");
  // adviser-portal-advice-records AR21: read when the select is opened, and not before.
  const [readAdvice, advice] = useLazyGetCustomerAdviceRecordsQuery();
  const [adviceRecordId, setAdviceRecordId] = useState("");
  const [preview, setPreview] = useState<OrderPreview | null>(null);
  const [reviewing, setReviewing] = useState(false);
  const [fields, setFields] = useState<Record<string, string[]>>({});
  const [messages, setMessages] = useState<string[]>([]);
  const wanted = useDebouncedValue(`${side}|${instrumentId}|${quantity}`, 300);

  useEffect(() => {
    const [wantedSide, wantedInstrument, wantedQuantity] = wanted.split("|");
    const amount = Number(wantedQuantity);
    if (!accountId || !wantedInstrument || !(amount > 0)) {
      return;
    }
    let stale = false;
    previewOrder({ accountId, instrumentId: wantedInstrument, side: wantedSide, quantity: amount })
      .unwrap()
      .then((result) => {
        if (!stale) {
          setPreview(result);
          setFields({});
          setMessages([]);
        }
      })
      .catch((error: unknown) => {
        if (!stale) {
          const result = problemMessages(error);
          setPreview(null);
          setFields(result.fields);
          setMessages(result.messages);
        }
      });
    return () => {
      stale = true;
    };
  }, [accountId, previewOrder, wanted]);

  if (!account.data) {
    return <Muted>Loading…</Muted>;
  }

  const from = account.data;
  const customerId = from.customerId;
  const places = (code: string) => currencies.data?.find((item) => item.code === code)?.decimalPlaces;
  const held = holdings.data?.items ?? [];
  const rows: InstrumentRow[] = side === "Buy"
    ? (instruments.data?.items ?? []).map((item) => ({
      id: item.id,
      symbol: item.symbol,
      name: item.name,
      // orders R9: an order buys in the account's currency only.
      note: item.quoteCurrency === from.currency ? item.quoteCurrency : `Quoted in ${item.quoteCurrency}`,
      disabled: item.quoteCurrency !== from.currency,
    }))
    : held.map((item) => ({
      id: item.instrumentId,
      symbol: item.symbol,
      name: item.name,
      note: `${item.availableQuantity ?? item.quantity} available`,
    }));
  const chosen = rows.find((row) => row.id === instrumentId);
  const holding = held.find((item) => item.instrumentId === instrumentId);

  function change(apply: () => void) {
    apply();
    setPreview(null);
    setReviewing(false);
  }

  async function onConfirm() {
    try {
      const created = await place({
        body: {
          accountId: from.id,
          instrumentId,
          side,
          quantity: Number(quantity),
          memo: memo.trim() === "" ? null : memo.trim(),
          ...(adviceRecordId ? { adviceRecordId } : {}),
        },
        idempotencyKey,
      }).unwrap();
      void navigate(`/orders/${created.id}`);
    } catch (error: unknown) {
      const result = problemMessages(error);
      setFields(result.fields);
      setMessages(result.messages);
      setReviewing(false);
    }
  }

  return (
    <Page>
      <PageHeading title="Place order" />
      {(account.data?.unpaidAdvisoryFee ?? 0) > 0 && account.data ? (
        // adviser-portal-advisory-fees FA28: the preview sentence is as before.
        <Muted>
          {unpaidFeeFormLine(
            formatMoney(
              account.data.unpaidAdvisoryFee ?? 0,
              account.data.currency,
              currencies.data?.find((item) => item.code === account.data?.currency)?.decimalPlaces ?? 2,
            ),
          )}
        </Muted>
      ) : null}
      <Messages messages={messages} />
      <FieldError messages={fields.accountid} />
      {/* adviser-portal-place-order "Layout": the form at the left, the account at the right, from the lg breakpoint. */}
      <div className="grid items-start gap-4 lg:grid-cols-3">
        <div className="flex flex-col gap-4 lg:col-span-2">
          <Card>
            <CardContent>
              <form id="place-order-form" className="flex flex-col gap-4" onSubmit={(event: FormEvent) => { event.preventDefault(); setReviewing(true); }}>
                <SegmentedField id="order-side" label="Side" value={side} options={sides}
                  onChange={(next) => change(() => { setSide(next); setInstrumentId(""); setSearch(""); })} />
                <InstrumentField rows={rows} text={search} onTextChange={setSearch} value={instrumentId}
                  onChoose={(id) => change(() => setInstrumentId(id))}
                  empty={side === "Sell" ? "This account has no holdings to sell." : undefined} />
                <FieldError messages={fields.instrumentid} />
                <TextField id="order-quantity" label="Quantity" inputMode="decimal" value={quantity} required
                  onChange={(event) => change(() => setQuantity(event.target.value))} />
                {chosen ? (
                  // adviser-portal-place-order PO6.
                  <Muted>
                    {holding ? `You hold ${holding.quantity} ${chosen.symbol} in this account.` : `You hold no ${chosen.symbol} in this account.`}
                  </Muted>
                ) : null}
                <FieldError messages={fields.quantity} />
                {preview ? <p className="text-muted-foreground text-sm">{previewSentence(side, preview, places(preview.currency), customerId !== null)}</p> : null}
                <TextField id="order-memo" width="full" label="Memo" value={memo} maxLength={200}
                  onChange={(event) => { setMemo(event.target.value); setReviewing(false); }} />
                <FieldError messages={fields.memo} />
                {customerId === null ? null : (
                  <div className="flex flex-col gap-2">
                    <SelectField id="order-advice" width="full" label="Advice it comes from" value={adviceRecordId}
                      onOpen={() => void readAdvice({ customerId: customerId, status: "Given" })}
                      onChange={(event) => { setAdviceRecordId(event.target.value); setReviewing(false); }}>
                      <SelectItem value="">None</SelectItem>
                      {(advice.data?.items ?? []).map((record) => (
                        <SelectItem key={record.id} value={record.id}>{recordName(record)}</SelectItem>
                      ))}
                      {advice.data ? null : (
                        <SelectItem value="status" disabled>{advice.isError ? "The advice could not be read." : "Loading…"}</SelectItem>
                      )}
                    </SelectField>
                    <Hint>Optional. It marks nothing and stops nothing.</Hint>
                    <FieldError messages={fields.advicerecordid} />
                  </div>
                )}
              </form>
            </CardContent>
            <CardFooter className="flex-wrap justify-between gap-3 border-t">
              <p className="text-sm">
                {preview && chosen ? (
                  // adviser-portal-place-order PO8: the order in words, with the estimate the preview sentence opens with.
                  <>
                    {`${side} `}
                    <strong className="font-semibold">{`${Number(quantity)} ${chosen.symbol}`}</strong>
                    {", about "}
                    <strong className="font-semibold tabular-nums">
                      {formatMoney(preview.estimatedGross, preview.currency, places(preview.currency) ?? 2)}
                    </strong>
                  </>
                ) : null}
              </p>
              <div className="flex items-center gap-2">
                <Link to={`/accounts/${accountId}`} className={cn(buttonVariants({ variant: "ghost" }))}>
                  Cancel
                </Link>
                <Button type="submit" form="place-order-form" disabled={!preview}>
                  Review order
                </Button>
              </div>
            </CardFooter>
          </Card>
          {reviewing && preview ? (
            <Card>
              <CardContent className="flex flex-col gap-3">
                {/* adviser-portal-place-order PO10: the action in words where it is committed. */}
                <p className="font-semibold">{`${side} ${Number(quantity)} ${chosen?.symbol ?? ""} in ${from.name} (${from.managedFundName ?? from.customerName})`}</p>
                <p>{previewSentence(side, preview, places(preview.currency), customerId !== null)}</p>
                <p>{limitSentence(side, preview)}</p>
                <FormActions>
                  <Button type="button" disabled={isLoading} onClick={() => void onConfirm()}>
                    Confirm order
                  </Button>
                </FormActions>
              </CardContent>
            </Card>
          ) : null}
        </div>
        <div className="flex flex-col gap-4">
          <AccountCard account={from} />
          <CashCard account={from} places={places(from.currency)} side={side} preview={preview} />
          <HoldingsCard holdings={held} side={side}
            chosen={chosen ? { id: chosen.id, symbol: chosen.symbol, name: chosen.name, orderQuantity: preview ? Number(quantity) : null } : null} />
        </div>
      </div>
    </Page>
  );
}
