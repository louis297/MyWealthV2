import { useState, type FormEvent } from "react";
import { Link, useParams, useSearchParams } from "react-router";
import { DetailGrid, DetailItem, Messages, Muted, Page, PageHeading, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type Account,
  type AccountValuation,
  type ValuationHolding,
  useGetAccountQuery,
  useGetAccountValuationOfDayQuery,
  useGetStoredValuationOfDayQuery,
} from "@/features/accounts/accountsApi";
import { dayEndText, dayRefusal, faultNote, notValuedReason, pageDay, unvaluedSentence, whichRead } from "@/features/accountValuation/valuationDay";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
import { rateLine } from "@/features/transactions/fxFormat";
import { formatMoney } from "@/shared/format/money";
import { addDays, lastFinalDay, utcDate } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

/** VD3: the messages of a 400 on `Date`, which go under the input. */
function dateErrors(error: unknown): string[] {
  const data = (error as { status?: unknown; data?: { errors?: Record<string, string[]> } } | undefined)?.data;
  return Object.entries(data?.errors ?? {})
    .filter(([key]) => key.toLowerCase() === "date")
    .flatMap(([, values]) => values);
}

function FieldMessage({ id, messages }: { id: string; messages: string[] }) {
  return messages.length > 0 ? (
    <p id={id} className="text-sm text-destructive">
      {messages.join(" ")}
    </p>
  ) : null;
}

/** VD2, VD3: the day input, Show, the day before and after, and the day line. */
function DayPicker({ day, today, errors }: { day: string; today: string; errors: string[] }) {
  const [, setSearch] = useSearchParams();
  const [value, setValue] = useState(day);
  const [refusal, setRefusal] = useState<string | null>(null);
  const messages = refusal ? [refusal] : errors;

  function onShow(event: FormEvent) {
    event.preventDefault();
    const refused = dayRefusal(value);
    setRefusal(refused);
    if (!refused) {
      setSearch({ date: value });
    }
  }

  return (
    <form className="flex flex-col gap-2" noValidate onSubmit={onShow}>
      <div className="flex flex-wrap items-end gap-2">
        <div className="w-48">
          <TextField
            id="valuation-day"
            label="Day (UTC)"
            type="date"
            max={today}
            value={value}
            aria-describedby="valuation-day-error valuation-day-help"
            aria-invalid={messages.length > 0 ? true : undefined}
            onChange={(event) => {
              setValue(event.target.value);
              setRefusal(null);
            }}
          />
        </div>
        <Button type="submit">Show</Button>
        <Link to={`?date=${addDays(day, -1)}`} className={cn(buttonVariants({ variant: "outline" }))}>
          Previous day
        </Link>
        {day < today ? (
          <Link to={`?date=${addDays(day, 1)}`} className={cn(buttonVariants({ variant: "outline" }))}>
            Next day
          </Link>
        ) : null}
      </div>
      <FieldMessage id="valuation-day-error" messages={messages} />
      <p id="valuation-day-help" className="text-sm text-muted-foreground">
        {`${day} UTC. It counts every transaction with a booked time before ${dayEndText(day)}.`}
      </p>
    </form>
  );
}

/** VD6, VD7 (stored days SD5-SD8): which read the page shows, and what that read is. */
function ReadLine({
  account,
  day,
  today,
  ledger,
  valuedAt,
  fellBack,
}: {
  account: Account;
  day: string;
  today: string;
  ledger: boolean;
  valuedAt: string | null;
  fellBack: boolean;
}) {
  const linkClass = "text-sm underline underline-offset-4";
  const custodial = account.custodyMode === "Custodial";
  const valuedThrough = account.valuedThrough ?? null;
  if (valuedAt !== null) {
    return (
      <div className="flex flex-col gap-1">
        <p className="text-sm">
          {`Stored valuation, stored ${formatInstant(valuedAt)}. It is what the platform keeps for this day, and it does not change.`}
        </p>
        {custodial ? null : (
          <p className="text-sm text-muted-foreground">
            The day is in the closed period of the firm: no transaction can be entered into it or reversed.
          </p>
        )}
        <Link to={`?date=${day}&read=ledger`} className={linkClass}>
          Work this day out from the ledger now
        </Link>
      </div>
    );
  }
  const storedDay = ledger && whichRead(account, day, false) === "stored";
  // SD7: a day of an External account after its last stored day, or of one with none, can still change.
  const open = valuedThrough === null || day > valuedThrough;
  const lines = [
    storedDay ? "It is not the stored valuation of this day." : null,
    (custodial && !storedDay && day <= lastFinalDay()) || (!custodial && fellBack)
      ? "There is no stored valuation of this day."
      : null,
    !custodial && open ? "A transaction entered later with an earlier booked time changes this day." : null,
    !custodial && valuedThrough !== null && day > valuedThrough
      ? `This account is stored through ${valuedThrough} UTC. A later day is stored once the firm has closed it.`
      : null,
    day === today ? `Today so far: the day ends at ${dayEndText(day)}.` : null,
    day > lastFinalDay() ? "Prices and exchange rates of this day are not final yet." : null,
  ].filter((line): line is string => line !== null);
  return (
    <div className="flex flex-col gap-1">
      <p className="text-sm">Worked out now from the ledger.</p>
      {lines.map((line) => (
        <p key={line} className="text-sm text-muted-foreground">
          {line}
        </p>
      ))}
      {storedDay ? (
        <Link to={`?date=${day}`} className={linkClass}>
          Show the stored valuation
        </Link>
      ) : null}
    </div>
  );
}

/** VD8: the cash, the holdings value and the total of the day, in the Account's currency. */
function Totals({ valuation, places }: { valuation: AccountValuation; places?: number }) {
  return (
    <div className="flex flex-col gap-3">
      <DetailGrid>
        <DetailItem label="Cash">{formatMoney(valuation.cash, valuation.currency, places)}</DetailItem>
        <DetailItem label="Holdings">{formatMoney(valuation.holdingsValue, valuation.currency, places)}</DetailItem>
        <DetailItem label="Total">{formatMoney(valuation.total, valuation.currency, places)}</DetailItem>
      </DetailGrid>
      {!valuation.complete ? <p className="text-sm">{unvaluedSentence(valuation.unvaluedCount)}</p> : null}
      {valuation.holdings.length === 0 ? <Muted>No holdings on this day.</Muted> : null}
    </div>
  );
}

/** "Numbers": at least the places of the currency, and up to `most`. */
function figure(value: number, currency: string, places: number | undefined, most: number) {
  const least = places ?? 0;
  const text = new Intl.NumberFormat("en-US", {
    minimumFractionDigits: least,
    maximumFractionDigits: Math.max(least, most),
  }).format(value);
  return `${text} ${currency}`;
}

/** "Numbers": a quantity as sent, grouped, up to 8 decimal places. */
function quantityText(value: number) {
  return new Intl.NumberFormat("en-US", { maximumFractionDigits: 8 }).format(value);
}

function Under({ children }: { children: string }) {
  return <p className="text-muted-foreground text-xs whitespace-normal">{children}</p>;
}

/** VD12: the cost by `costStatus`. */
function costText(item: ValuationHolding, costCurrency: string, places: (code: string) => number | undefined) {
  switch (item.costStatus) {
    case "Known":
      return item.cost !== null ? figure(item.cost, costCurrency, places(costCurrency), 4) : "—";
    case "WalkFault":
      return "Not known";
    case "NotRecorded":
      return "Not stored";
    default:
      return "—";
  }
}

/** VD9–VD11: one line of the day, as the server gives it. The page works out no figure. */
function Line({
  item,
  day,
  currency,
  places,
}: {
  item: ValuationHolding;
  day: string;
  currency: string;
  places: (code: string) => number | undefined;
}) {
  const quote = item.price?.currency ?? item.costCurrency ?? "";
  const costCurrency = item.costCurrency ?? quote;
  const rate =
    item.fx && item.price
      ? rateLine({ baseCurrency: item.price.currency, quoteCurrency: currency, rate: item.fx.rate, rateAsOfDate: item.fx.date })
      : null;
  const marketValue = item.marketValue !== null ? formatMoney(item.marketValue, quote, places(quote)) : null;
  return (
    <TableRow>
      <TableCell>
        <p>{item.symbol}</p>
        <Under>{item.name}</Under>
      </TableCell>
      <TableCell numeric>
        <p>{quantityText(item.quantity)}</p>
        {/* account-valuation R18: the quantity restated for an action that the price already follows. */}
        {item.ledgerQuantity !== item.quantity ? (
          <Under>
            {`${quantityText(item.ledgerQuantity)} in the ledger. Restated for a share split or bonus issue that the price already follows.`}
          </Under>
        ) : null}
      </TableCell>
      <TableCell numeric>
        {item.price ? (
          <>
            <p>{formatMoney(item.price.amount, item.price.currency, places(item.price.currency))}</p>
            {item.price.date !== day ? <Under>{`as of ${item.price.date}`}</Under> : null}
          </>
        ) : (
          "—"
        )}
      </TableCell>
      <TableCell numeric>
        {item.status === "Valued" && item.value !== null ? (
          <p>{formatMoney(item.value, currency, places(currency))}</p>
        ) : (
          <>
            <p>Not valued</p>
            <Under>{notValuedReason(item.status, quote, currency)}</Under>
          </>
        )}
        {/* The market value in the quote currency where a value was converted or none was made. */}
        {marketValue && (item.status !== "Valued" || item.fx) ? <Under>{marketValue}</Under> : null}
        {rate ? <Under>{rate}</Under> : null}
      </TableCell>
      <TableCell numeric>{costText(item, costCurrency, places)}</TableCell>
      <TableCell numeric>{item.averageCost !== null ? figure(item.averageCost, costCurrency, places(costCurrency), 8) : "—"}</TableCell>
      <TableCell numeric>
        {item.unrealisedGain !== null ? figure(item.unrealisedGain, costCurrency, places(costCurrency), 4) : "—"}
      </TableCell>
    </TableRow>
  );
}

/** VD9: one row per holding of the day, in the order the server gives; VD12, VD13: the notes under the table. */
function Lines({
  valuation,
  places,
}: {
  valuation: AccountValuation;
  places: (code: string) => number | undefined;
}) {
  const faults = valuation.holdings.filter((item) => item.costStatus === "WalkFault").map((item) => item.symbol);
  const notStored = valuation.holdings.some((item) => item.costStatus === "NotRecorded");
  return (
    <>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Holdings">
            <TableHeader>
              <TableRow>
                <TableHead>Instrument</TableHead>
                <TableHead numeric>Quantity</TableHead>
                <TableHead numeric>Price</TableHead>
                <TableHead numeric>{`Value (${valuation.currency})`}</TableHead>
                <TableHead numeric>Cost</TableHead>
                <TableHead numeric>Average cost</TableHead>
                <TableHead numeric>Unrealised gain</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {valuation.holdings.map((item) => (
                <Line key={item.instrumentId} item={item} day={valuation.date} currency={valuation.currency} places={places} />
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <div className="flex flex-col gap-1 text-sm text-muted-foreground">
        <p>
          {`Cost, average cost and unrealised gain are in the currency each instrument is quoted in. They are not converted into ${valuation.currency}, and they have no total.`}
        </p>
        {faults.length > 0 ? <p>{faultNote(faults)}</p> : null}
        {notStored ? (
          <div>
            <p>The cost was not stored with this day: the day was stored before the platform kept cost.</p>
            <Link to={`?date=${valuation.date}&read=ledger`} className="underline underline-offset-4">
              Work this day out from the ledger now
            </Link>
          </div>
        ) : null}
      </div>
    </>
  );
}

/** adviser-portal-valuation-of-a-day VD1–VD15: the valuation of one day of an account. */
export function AccountValuationPage() {
  const { id = "" } = useParams();
  const [search] = useSearchParams();
  const today = utcDate();
  const day = pageDay(search.get("date"));
  const refused = dayRefusal(day);
  const ledger = search.get("read") === "ledger";
  const account = useGetAccountQuery(id);
  const currencies = useGetCurrenciesQuery();
  const read = account.data ? whichRead(account.data, day, ledger) : null;
  const stored = useGetStoredValuationOfDayQuery({ id, date: day }, { skip: read !== "stored" || refused !== null });
  // VD5: a stored day that answers 404 is before the account was opened; the valuation read answers it.
  const fellBack = read === "stored" && isNotFound(stored.error);
  // VD15: the valuation read is asked again each time the page opens and each time the day changes.
  const live = useGetAccountValuationOfDayQuery(
    { id, date: day },
    { skip: !(read === "ledger" || fellBack) || refused !== null, refetchOnMountOrArgChange: true },
  );

  if (isNotFound(account.error)) {
    return <Muted>Not found</Muted>;
  }

  const data = account.data;
  const places = (code: string) => currencies.data?.find((currency) => currency.code === code)?.decimalPlaces;
  const errors = refused ? [refused] : dateErrors(live.error);
  const failed = (live.isError && errors.length === 0) || (stored.isError && !fellBack);
  // Every figure on the page comes from one read (adviser-portal-valuation-of-a-day "Which read").
  // currentData: a figure of the day before is never shown while the next day loads.
  const shown = read === "stored" && !fellBack ? stored.currentData : live.currentData;
  const valuedAt = read === "stored" && !fellBack && stored.currentData ? stored.currentData.valuedAt : null;

  return (
    <Page>
      <PageHeading
        title="Value on a day"
        description={
          data ? (
            <>
              <Link to={`/accounts/${data.id}`} className="underline underline-offset-4">
                {data.name}
              </Link>{" "}
              <span>{`${data.custodyMode} · ${data.currency}`}</span>
            </>
          ) : null
        }
      />
      <Section title="Day">
        <Card>
          <CardContent className="flex flex-col gap-3">
            <DayPicker key={day} day={day} today={today} errors={errors} />
            {data && shown && !refused ? (
              <ReadLine account={data} day={day} today={today} ledger={ledger} valuedAt={valuedAt} fellBack={fellBack} />
            ) : null}
          </CardContent>
        </Card>
      </Section>
      {shown && !refused ? (
        <Section title="Totals">
          <Card>
            <CardContent>
              <Totals valuation={shown} places={places(shown.currency)} />
            </CardContent>
          </Card>
        </Section>
      ) : null}
      {shown && !refused && shown.holdings.length > 0 ? (
        <Section title="Holdings">
          <Lines valuation={shown} places={places} />
        </Section>
      ) : null}
      {failed ? <Messages messages={["The valuation could not be loaded."]} /> : null}
    </Page>
  );
}
