import { type FormEvent, useState } from "react";
import { Link, Navigate, useNavigate, useParams, useSearchParams } from "react-router";
import { FormActions, Messages, Muted, Section, TextField } from "@/components/portal";
import { Button, buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Field, FieldLabel } from "@/components/ui/field";
import { Textarea } from "@/components/ui/textarea";
import { text } from "@/features/dueDiligence/formFields";
import { FieldMessages, isConflict, noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { FormPart, numberOf } from "@/features/managedFunds/formParts";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import {
  type PricingError,
  type PricingErrorBody,
  useChangePricingErrorMutation,
  useGetPricingErrorQuery,
  useGetUnitPriceChecksQuery,
  useRecordPricingErrorMutation,
} from "@/features/pricingErrors/pricingErrorsApi";
import { lastDayOfACheck } from "@/features/pricingErrors/pricingErrorText";
import { cn } from "cn";

/** fund-pricing-errors R12. */
const mostDays = 366;

type DayDraft = { key: number; date: string; value: string };
type Draft = { cause: string; foundOn: string; noticeText: string; days: Omit<DayDraft, "key">[] };

const emptyDay = { date: "", value: "" };

/** A row for each day of the error, 1 to 366. */
function DayRows({
  days,
  currency,
  fields,
  filled,
  onChange,
}: {
  days: DayDraft[];
  currency: string;
  fields: Record<string, string[]>;
  filled: boolean;
  onChange: (days: DayDraft[]) => void;
}) {
  const change = (key: number, changes: Partial<DayDraft>) => onChange(days.map((day) => (day.key === key ? { ...day, ...changes } : day)));
  return (
    <fieldset className="flex flex-col gap-3" aria-labelledby="pricing-error-days">
      <legend id="pricing-error-days" className="mb-2 text-sm font-medium">Days</legend>
      {filled ? (
        <p className="text-sm">
          Filled in from a price check made now: the net asset value of each day as the books stand now. Change a figure where your
          firm states another.
        </p>
      ) : null}
      <FieldMessages messages={fields.Days} />
      {days.map((day, index) => (
        <div key={day.key} className="flex flex-wrap items-start gap-3">
          <FormPart messages={fields[`Days[${index}].Date`]}>
            <TextField
              id={`pricing-error-day-${day.key}`} width="short" type="date" label="Day" value={day.date}
              onChange={(event) => change(day.key, { date: event.target.value })}
            />
          </FormPart>
          <FormPart messages={fields[`Days[${index}].CorrectNetAssetValue`]}>
            <TextField
              id={`pricing-error-value-${day.key}`} label={`Net asset value the day should have had, in ${currency}`} inputMode="decimal"
              value={day.value} onChange={(event) => change(day.key, { value: event.target.value })}
            />
          </FormPart>
          {days.length > 1 ? (
            <Button
              type="button" variant="outline" className="sm:mt-[calc(0.75rem*1.375+0.5rem)]"
              onClick={() => onChange(days.filter((item) => item.key !== day.key))}
            >
              Remove
            </Button>
          ) : null}
        </div>
      ))}
      <Muted>
        Each day is a pricing day whose price is published and whose dealing is done. The figure is one net asset value, after the
        fund charges of the day.
      </Muted>
      <div>
        <Button
          type="button" size="sm" variant="outline" disabled={days.length >= mostDays}
          onClick={() => onChange([...days, { ...emptyDay, key: Math.max(...days.map((day) => day.key)) + 1 }])}
        >
          Add a day
        </Button>
      </div>
    </fieldset>
  );
}

function ErrorForm({
  start,
  filled = false,
  back,
  send,
}: {
  start: Draft;
  /** Whether a figure of the rows came from a price check. */
  filled?: boolean;
  back: string;
  send: (body: PricingErrorBody) => Promise<void>;
}) {
  const { fund } = useFundPage();
  const [cause, setCause] = useState(start.cause);
  const [foundOn, setFoundOn] = useState(start.foundOn);
  const [noticeText, setNoticeText] = useState(start.noticeText);
  const [days, setDays] = useState<DayDraft[]>(() => start.days.map((day, key) => ({ ...day, key })));
  const [problems, setProblems] = useState<Problems>(noProblems);
  const [busy, setBusy] = useState(false);

  function onDays(next: DayDraft[]) {
    if (next.length !== days.length) {
      // The messages of the rows name them by their place, which has moved.
      setProblems(noProblems);
    }
    setDays(next);
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setProblems(noProblems);
    setBusy(true);
    try {
      await send({
        cause: cause.trim(),
        foundOn: text(foundOn),
        noticeText: text(noticeText),
        days: days.map((day) => ({ date: text(day.date), correctNetAssetValue: numberOf(day.value) })),
      });
    } catch (error: unknown) {
      const rows = days.flatMap((_, index) => [`Days[${index}].Date`, `Days[${index}].CorrectNetAssetValue`]);
      setProblems(problemsOf(error, ["Cause", "FoundOn", "NoticeText", "Days", ...rows]));
    }
    setBusy(false);
  }

  return (
    <Card>
      <CardContent>
        <form className="flex flex-col gap-4" onSubmit={(event) => void onSubmit(event)}>
          <FormPart
            messages={problems.fields.Cause}
            hints={["The nature and the cause of the error, in your firm's words. It is printed on the Pricing Error Report as written."]}
          >
            <Field width="full">
              <FieldLabel htmlFor="pricing-error-cause">Cause</FieldLabel>
              <Textarea id="pricing-error-cause" maxLength={2000} value={cause} onChange={(event) => setCause(event.target.value)} />
            </Field>
          </FormPart>
          <FormPart messages={problems.fields.FoundOn} hints={["The day your firm became aware of the error."]}>
            <TextField
              id="pricing-error-found-on" width="short" type="date" label="Found on" value={foundOn}
              onChange={(event) => setFoundOn(event.target.value)}
            />
          </FormPart>
          <FormPart
            messages={problems.fields.NoticeText}
            hints={["Printed on the notice of each account that got too little, as written. It is needed before the error is proposed as material."]}
          >
            <Field width="full">
              <FieldLabel htmlFor="pricing-error-notice">What the notice tells a unit holder (optional)</FieldLabel>
              <Textarea id="pricing-error-notice" maxLength={1000} value={noticeText} onChange={(event) => setNoticeText(event.target.value)} />
            </Field>
          </FormPart>
          <DayRows days={days} currency={fund.baseCurrency} fields={problems.fields} filled={filled} onChange={onDays} />
          <Muted>
            Saving works the error out: the correct price of each day, its size beside the threshold of the fund, every instruction
            dealt at those prices, and what each account got too little or too much. A draft posts nothing and tells nobody. The
            published prices are not changed.
          </Muted>
          <Messages messages={problems.general} />
          <FormActions>
            <Button type="submit" disabled={busy}>Save</Button>
            <Link to={back} className={cn(buttonVariants({ variant: "outline" }))}>Cancel</Link>
          </FormActions>
        </form>
      </CardContent>
    </Card>
  );
}

/** The days that `?days=` names, each once, oldest first. */
const namedDays = (value: string | null) => [...new Set((value ?? "").split(",").filter((day) => /^\d{4}-\d{2}-\d{2}$/.test(day)))].sort();

/** PE9: a new error of the days that a price check named has the checked net asset value of each, as the books stand now. */
function NewError() {
  const { fund, base } = useFundPage();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const [record] = useRecordPricingErrorMutation();
  const days = namedDays(params.get("days"));
  const [first, last] = [days[0], days.at(-1)];
  const isChecked = first !== undefined && last !== undefined && last <= lastDayOfACheck(first);
  const checks = useGetUnitPriceChecksQuery(
    { fundId: fund.id, from: first ?? "", to: last ?? "" },
    { skip: !isChecked, refetchOnMountOrArgChange: true },
  );

  async function send(body: PricingErrorBody) {
    const { id } = await record({ fundId: fund.id, body }).unwrap();
    void navigate(`${base}/pricing-errors/${id}`);
  }

  if (isChecked && checks.isFetching) {
    return <Muted>Loading…</Muted>;
  }
  const figureOf = (date: string) => {
    const check = checks.isSuccess ? checks.currentData?.items.find((item) => item.date === date) : undefined;
    return check?.complete ? String(check.checkedNetAssetValue) : "";
  };
  const rows = days.map((date) => ({ date, value: figureOf(date) }));
  return (
    <Section title="Record a pricing error">
      <ErrorForm
        key={days.join()}
        start={{ cause: "", foundOn: "", noticeText: "", days: rows.length > 0 ? rows : [emptyDay] }}
        filled={rows.some((row) => row.value !== "")} back={`${base}/pricing-errors`} send={send}
      />
    </Section>
  );
}

const draftOf = (error: PricingError): Draft => ({
  cause: error.cause,
  foundOn: error.foundOn,
  noticeText: error.noticeText ?? "",
  days: error.days.map((day) => ({ date: day.date, value: String(day.correctNetAssetValue) })),
});

function EditError({ errorId }: { errorId: string }) {
  const { fund, base } = useFundPage();
  const navigate = useNavigate();
  const { data: error, isError, refetch } = useGetPricingErrorQuery({ fundId: fund.id, errorId });
  const [change] = useChangePricingErrorMutation();
  // Another person changed the error since it was read: the sentence stands over the error as read again.
  const [changed, setChanged] = useState(false);
  const record = `${base}/pricing-errors/${errorId}`;

  async function send(current: PricingError, body: PricingErrorBody) {
    setChanged(false);
    try {
      await change({ fundId: fund.id, errorId, body: { ...body, rowVersion: current.rowVersion } }).unwrap();
      void navigate(record);
    } catch (caught: unknown) {
      if (!isConflict(caught)) {
        throw caught;
      }
      setChanged(true);
      void refetch();
    }
  }

  if (!error) {
    return <Muted>{isError ? "This pricing error could not be read." : "Loading…"}</Muted>;
  }
  if (!error.allowed.includes("Change")) {
    return <Navigate to={record} replace />;
  }
  return (
    <Section title="Edit the pricing error">
      <Messages messages={changed ? ["Another person changed this pricing error. It is below as it is now."] : []} />
      <ErrorForm key={error.rowVersion} start={draftOf(error)} back={record} send={(body) => send(error, body)} />
    </Section>
  );
}

/** adviser-portal-fund-pricing-errors "The form of a pricing error" (PE8 to PE10). */
export function PricingErrorFormPage() {
  const { errorId } = useParams();
  const { fund, base, mayChange } = useFundPage();
  if (!mayChange || !fund.unit) {
    return <Navigate to={`${base}/pricing-errors`} replace />;
  }
  return errorId ? <EditError errorId={errorId} /> : <NewError />;
}
