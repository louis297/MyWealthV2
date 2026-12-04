import { useState, type FormEvent } from "react";
import { Link, useParams, useSearchParams } from "react-router";
import { DetailGrid, DetailItem, Messages, Muted, Page, PageHeading, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import {
  type AccountValuation,
  type ValuationHolding,
  useGetAccountQuery,
  useGetAccountValuationOfDayQuery,
  useGetStoredValuationOfDayQuery,
} from "@/features/accounts/accountsApi";
import { custodyLabel, externalNote } from "@/features/accounts/custodyLabel";
import { dayEndText, dayRefusal, pageDay, readsStored } from "@/features/accounts/valuationDay";
import { formatMoney, formatNumber } from "@/shared/format/money";
import { addDays, lastFinalDay, utcDate } from "@/shared/time/days";
import { cn } from "cn";

function isNotFound(error: unknown) {
  return typeof error === "object" && error !== null && "status" in error && error.status === 404;
}

/** VD3: the messages of a 400 on `Date`, which go under the input. */
function dateErrors(error: unknown): string[] {
  const data = (error as { data?: { errors?: Record<string, string[]> } } | undefined)?.data;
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

/** C54 (VD2, VD3): the day input, Show, the day before and after, and the day line. */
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

/** C55: the cash, the holdings value and the total of the day, as sent, grouped. */
function Totals({ valuation }: { valuation: AccountValuation }) {
  return (
    <div className="flex flex-col gap-3">
      <DetailGrid>
        <DetailItem label="Cash">{formatMoney(valuation.cash, valuation.currency)}</DetailItem>
        <DetailItem label="Holdings">{formatMoney(valuation.holdingsValue, valuation.currency)}</DetailItem>
        <DetailItem label="Total">{formatMoney(valuation.total, valuation.currency)}</DetailItem>
      </DetailGrid>
      {!valuation.complete ? (
        <p className="text-sm">Some holdings could not be valued on this day. The total leaves them out.</p>
      ) : null}
      {valuation.holdings.length === 0 ? <Muted>No holdings on this day.</Muted> : null}
    </div>
  );
}

function Under({ children }: { children: string }) {
  return <p className="text-muted-foreground text-xs whitespace-normal">{children}</p>;
}

/** C55, C56: one line of the day in the Customer's words, as the server gives it. */
function Line({ item, day, currency }: { item: ValuationHolding; day: string; currency: string }) {
  const costCurrency = item.costCurrency ?? item.price?.currency ?? "";
  const valued = item.status === "Valued" && item.value !== null;
  return (
    <TableRow>
      <TableCell>
        <p>{item.symbol}</p>
        <Under>{item.name}</Under>
      </TableCell>
      <TableCell numeric>{formatNumber(item.quantity)}</TableCell>
      <TableCell numeric>
        {item.price ? (
          <>
            <p>{`${formatNumber(item.price.amount)} ${item.price.currency}`}</p>
            {item.price.date !== day ? <Under>{`as of ${item.price.date}`}</Under> : null}
          </>
        ) : (
          "—"
        )}
      </TableCell>
      <TableCell numeric>
        {valued ? (
          <>
            <p>{formatMoney(item.value ?? 0, currency)}</p>
            {item.fx && item.price && item.marketValue !== null ? (
              <>
                <Under>{formatMoney(item.marketValue, item.price.currency)}</Under>
                <Under>{`1 ${item.price.currency} = ${Number(item.fx.rate)} ${currency} (as of ${item.fx.date})`}</Under>
              </>
            ) : null}
          </>
        ) : (
          "Could not be valued on this day."
        )}
      </TableCell>
      <TableCell numeric>
        {item.costStatus === "Known" && item.cost !== null ? formatMoney(item.cost, costCurrency) : "Not available"}
      </TableCell>
      <TableCell numeric>{item.averageCost !== null ? `${formatNumber(item.averageCost)} ${costCurrency}` : "—"}</TableCell>
      <TableCell numeric>{item.unrealisedGain !== null ? formatMoney(item.unrealisedGain, costCurrency) : "—"}</TableCell>
    </TableRow>
  );
}

/** C55, C56: one row per holding of the day, in the order the server gives, and the notes under the table. */
function Lines({ valuation }: { valuation: AccountValuation }) {
  const missing = valuation.holdings.some((item) => item.costStatus !== "Known");
  return (
    <>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Holdings">
            <TableHeader>
              <TableRow>
                <TableHead>Holding</TableHead>
                <TableHead numeric>Quantity</TableHead>
                <TableHead numeric>Price</TableHead>
                <TableHead numeric>{`Value (${valuation.currency})`}</TableHead>
                <TableHead numeric>Cost</TableHead>
                <TableHead numeric>Average cost</TableHead>
                <TableHead numeric>Gain or loss</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {valuation.holdings.map((item) => (
                <Line key={item.instrumentId} item={item} day={valuation.date} currency={valuation.currency} />
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <div className="flex flex-col gap-1 text-sm text-muted-foreground">
        {missing ? <p>The cost of some holdings is not available for this day. Contact your adviser.</p> : null}
        <p>
          Cost and gain or loss are in the currency each holding is priced in. A gain or loss is the value less the cost
          on this day; nothing has been sold.
        </p>
      </div>
    </>
  );
}

/** customer-portal C53–C56: the value of one day of an own account. */
export function AccountValuationPage() {
  const { id = "" } = useParams();
  const [search] = useSearchParams();
  const today = utcDate();
  const day = pageDay(search.get("date"));
  const refused = dayRefusal(day);
  const account = useGetAccountQuery(id);
  // C54: a Customer sees one valuation of a day, so the address has no read of its own.
  const readStored = account.data ? readsStored(account.data, day) : false;
  const stored = useGetStoredValuationOfDayQuery({ id, date: day }, { skip: !readStored || refused !== null });
  const fellBack = readStored && isNotFound(stored.error);
  const live = useGetAccountValuationOfDayQuery(
    { id, date: day },
    { skip: !account.data || (readStored && !fellBack) || refused !== null, refetchOnMountOrArgChange: true },
  );

  if (isNotFound(account.error)) {
    return <Muted>Not found</Muted>;
  }

  const data = account.data;
  const errors = refused ? [refused] : dateErrors(live.error);
  const failed = (live.isError && errors.length === 0) || (stored.isError && !fellBack);
  const shown = readStored && !fellBack ? stored.currentData : live.currentData;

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
              <span>{`${custodyLabel(data.custodyMode)} · ${data.currency}`}</span>
            </>
          ) : null
        }
      />
      {data?.custodyMode === "External" ? <Muted>{externalNote}</Muted> : null}
      <Section title="Day">
        <Card>
          <CardContent className="flex flex-col gap-3">
            <DayPicker key={day} day={day} today={today} errors={errors} />
            {shown && !refused && day > lastFinalDay() ? (
              <p className="text-sm text-muted-foreground">The prices of the last two days can still change.</p>
            ) : null}
          </CardContent>
        </Card>
      </Section>
      {shown && !refused ? (
        <Section title="Totals">
          <Card>
            <CardContent>
              <Totals valuation={shown} />
            </CardContent>
          </Card>
        </Section>
      ) : null}
      {shown && !refused && shown.holdings.length > 0 ? (
        <Section title="Holdings">
          <Lines valuation={shown} />
        </Section>
      ) : null}
      {failed ? <Messages messages={["The valuation could not be loaded."]} /> : null}
    </Page>
  );
}
