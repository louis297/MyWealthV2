import { useState, type FormEvent } from "react";
import { Link, useParams, useSearchParams } from "react-router";
import { Messages, Muted, Page, PageHeading, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import {
  useGetAccountQuery,
  useGetAccountValuationOfDayQuery,
  useGetStoredValuationOfDayQuery,
} from "@/features/accounts/accountsApi";
import { dayEndText, dayRefusal, pageDay, whichRead } from "@/features/accountValuation/valuationDay";
import { addDays, utcDate } from "@/shared/time/days";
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

/** adviser-portal-valuation-of-a-day VD1–VD15: the valuation of one day of an account. */
export function AccountValuationPage() {
  const { id = "" } = useParams();
  const [search] = useSearchParams();
  const today = utcDate();
  const day = pageDay(search.get("date"));
  const refused = dayRefusal(day);
  const ledger = search.get("read") === "ledger";
  const account = useGetAccountQuery(id);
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
          </CardContent>
        </Card>
      </Section>
      {failed ? <Messages messages={["The valuation could not be loaded."]} /> : null}
    </Page>
  );
}
