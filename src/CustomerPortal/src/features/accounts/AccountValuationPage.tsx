import { useState, type FormEvent } from "react";
import { Link, useParams, useSearchParams } from "react-router";
import { DetailGrid, DetailItem, Messages, Muted, Page, PageHeading, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import {
  type AccountValuation,
  useGetAccountQuery,
  useGetAccountValuationOfDayQuery,
  useGetStoredValuationOfDayQuery,
} from "@/features/accounts/accountsApi";
import { custodyLabel, externalNote } from "@/features/accounts/custodyLabel";
import { dayEndText, dayRefusal, pageDay, readsStored } from "@/features/accounts/valuationDay";
import { formatMoney } from "@/shared/format/money";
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
    <DetailGrid>
      <DetailItem label="Cash">{formatMoney(valuation.cash, valuation.currency)}</DetailItem>
      <DetailItem label="Holdings">{formatMoney(valuation.holdingsValue, valuation.currency)}</DetailItem>
      <DetailItem label="Total">{formatMoney(valuation.total, valuation.currency)}</DetailItem>
    </DetailGrid>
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
      {failed ? <Messages messages={["The valuation could not be loaded."]} /> : null}
    </Page>
  );
}
