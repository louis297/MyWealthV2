import { useState, type FormEvent } from "react";
import { Link, useParams, useSearchParams } from "react-router";
import { DetailGrid, DetailItem, Messages, Muted, Page, PageHeading, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import {
  type Account,
  type AccountValuation,
  useGetAccountQuery,
  useGetAccountValuationOfDayQuery,
  useGetStoredValuationOfDayQuery,
} from "@/features/accounts/accountsApi";
import { dayEndText, dayRefusal, pageDay, unvaluedSentence, whichRead } from "@/features/accountValuation/valuationDay";
import { useGetCurrenciesQuery } from "@/features/currencies/currenciesApi";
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

/** VD6, VD7: which read the page shows, and what that read is. */
function ReadLine({
  account,
  day,
  today,
  ledger,
  valuedAt,
}: {
  account: Account;
  day: string;
  today: string;
  ledger: boolean;
  valuedAt: string | null;
}) {
  const linkClass = "text-sm underline underline-offset-4";
  if (valuedAt !== null) {
    return (
      <div className="flex flex-col gap-1">
        <p className="text-sm">
          {`Stored valuation, stored ${formatInstant(valuedAt)}. It is what the platform keeps for this day, and it does not change.`}
        </p>
        <Link to={`?date=${day}&read=ledger`} className={linkClass}>
          Work this day out from the ledger now
        </Link>
      </div>
    );
  }
  const custodial = account.custodyMode === "Custodial";
  const storedDay = custodial && ledger && whichRead(account, day, false) === "stored";
  const lines = [
    storedDay ? "It is not the stored valuation of this day." : null,
    custodial && !storedDay && day <= lastFinalDay() ? "There is no stored valuation of this day." : null,
    !custodial ? "A transaction entered later with an earlier booked time changes this day." : null,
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
              <ReadLine account={data} day={day} today={today} ledger={ledger} valuedAt={valuedAt} />
            ) : null}
          </CardContent>
        </Card>
      </Section>
      {shown && !refused ? (
        <Section title="Totals">
          <Card>
            <CardContent>
              <Totals
                valuation={shown}
                places={currencies.data?.find((currency) => currency.code === shown.currency)?.decimalPlaces}
              />
            </CardContent>
          </Card>
        </Section>
      ) : null}
      {failed ? <Messages messages={["The valuation could not be loaded."]} /> : null}
    </Page>
  );
}
