import { type ReactNode, useState } from "react";
import { Link } from "react-router";
import { Muted, Section, SegmentedField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { Performance, PerformanceDay } from "@/features/performance/performanceApi";
import { type PeriodChoice, periodChoices } from "@/features/performance/periods";
import { dayNumber } from "@/shared/chart/ticks";
import { type ChartPoint, ValueChart } from "@/shared/components/ValueChart";
import { formatAmount, formatMoney } from "@/shared/format/money";
import { formatReturn, returnToDate } from "@/shared/format/percent";
import { addDays } from "@/shared/time/days";

// adviser-portal-performance: the section "Value and return", drawn by one component for an account and for a
// Customer. The page adds nothing up: every figure is a field of the read, but the return to date of a day (RT13).

const title = "Value and return";
const referenceName = "Start value plus net money in";

/** The title with the four periods at its right, a sentence under it, the message of a 400, then the body. */
export function ValueAndReturnSection({
  choice,
  onChoose,
  enabled = () => true,
  sentence,
  error,
  children,
}: {
  choice: PeriodChoice;
  /** No buttons when it is not given: a subject that is not valued has no period to choose. */
  onChoose?: (choice: PeriodChoice) => void;
  enabled?: (choice: PeriodChoice) => boolean;
  sentence?: ReactNode;
  error?: string | null;
  children: ReactNode;
}) {
  return (
    <Section
      title={title}
      actions={
        onChoose ? (
          <div className="flex flex-wrap gap-1">
            {periodChoices.map((item) => (
              <Button
                key={item}
                type="button"
                size="sm"
                variant={item === choice ? "default" : "outline"}
                aria-pressed={item === choice}
                disabled={!enabled(item)}
                onClick={() => onChoose(item)}
              >
                {item}
              </Button>
            ))}
          </div>
        ) : null
      }
    >
      {error ? <p className="text-sm text-destructive">{error}</p> : null}
      {sentence}
      {children}
    </Section>
  );
}

/** The message of a 400 of a performance read, or null for another failure. */
export function badRequestMessage(error: unknown): string | null {
  if (typeof error !== "object" || error === null || (error as { status?: unknown }).status !== 400) {
    return null;
  }
  const data = (error as { data?: { errors?: Record<string, string[]>; detail?: string; title?: string } }).data;
  const messages = Object.values(data?.errors ?? {}).flat();
  return messages[0] ?? data?.detail ?? data?.title ?? "The period could not be read.";
}

/** The body of the section for a read: Loading…, the sentence of a failed read, or the two cards. */
export function PerformanceBody({
  read,
  cards,
}: {
  read: { currentData?: unknown; isError: boolean; error?: unknown };
  cards: ReactNode;
}) {
  if (read.isError) {
    return badRequestMessage(read.error) ? null : <Muted>The value and the return could not be read.</Muted>;
  }
  if (read.currentData === undefined) {
    return <Muted>Loading…</Muted>;
  }
  return <>{cards}</>;
}

type Day = PerformanceDay;

/** The chart card and the Return card, side by side from the `lg` breakpoint. */
export function PerformanceCards({
  performance,
  choice,
  decimalPlaces,
  reasonOf,
  dateHref,
  accountCurrency,
}: {
  performance: Performance & { days: Day[] };
  choice: PeriodChoice;
  decimalPlaces?: number;
  reasonOf: (day: Day) => string;
  dateHref?: (date: string) => string;
  /** On the card of an account: the line about the currency of the account. */
  accountCurrency?: boolean;
}) {
  return (
    <div className="grid gap-4 lg:grid-cols-3">
      <div className="min-w-0 lg:col-span-2">
        {/* The view Value is chosen on open and after each change of the period (RT6). */}
        <ChartCard
          key={choice}
          performance={performance}
          decimalPlaces={decimalPlaces}
          reasonOf={reasonOf}
          dateHref={dateHref}
        />
      </div>
      <ReturnCard performance={performance} decimalPlaces={decimalPlaces} accountCurrency={accountCurrency} />
    </div>
  );
}

/** "Money in", "Money out" and "Advisory fee" of a day, each when it is not 0 (RT8). */
function moneyLines(day: Day, money: (value: number) => string): string[] {
  if (day.moneyIn === null || day.moneyOut === null) {
    return ["Money in or out: not available"];
  }
  return [
    day.moneyIn !== 0 ? `Money in ${money(day.moneyIn)}` : null,
    day.moneyOut !== 0 ? `Money out ${money(day.moneyOut)}` : null,
    day.advisoryFee ? `Advisory fee ${money(day.advisoryFee)}` : null,
  ].filter((line): line is string => line !== null);
}

/** RT5: the days with an item of effect Flow, money in by an amount above 0, money out below; by its quantity with none. */
function flowMarks(performance: Performance): Map<string, { in: boolean; out: boolean }> {
  const marks = new Map<string, { in: boolean; out: boolean }>();
  for (const item of performance.flows) {
    if (item.effect !== "Flow") {
      continue;
    }
    const sign = item.amount !== null ? Math.sign(item.amount) : Math.sign(item.quantity ?? 0);
    if (sign === 0) {
      continue;
    }
    const mark = marks.get(item.date) ?? { in: false, out: false };
    marks.set(item.date, sign > 0 ? { ...mark, in: true } : { ...mark, out: true });
  }
  return marks;
}

function ChartCard({
  performance,
  decimalPlaces,
  reasonOf,
  dateHref,
}: {
  performance: Performance & { days: Day[] };
  decimalPlaces?: number;
  reasonOf: (day: Day) => string;
  dateHref?: (date: string) => string;
}) {
  const [view, setView] = useState<"value" | "return">("value");
  const money = (value: number) => formatMoney(value, performance.currency, decimalPlaces);
  const days = performance.days.filter((day) => day.value !== null);
  const marks = flowMarks(performance);
  const hasReturn = performance.timeWeighted?.status === "Ok";
  const shown = hasReturn ? view : "value";

  const valuePoints: ChartPoint[] = days.map((day) => {
    const reason = day.complete ? null : reasonOf(day);
    const lines = moneyLines(day, money);
    return {
      date: day.date,
      value: day.value!,
      incomplete: reason,
      reference: day.contributed,
      flows: marks.get(day.date),
      lines,
      valueText: [`${day.date}: ${money(day.value!)}`, ...lines, ...(reason ? [reason] : [])].join(". "),
    };
  });

  const returnPoints: ChartPoint[] = performance.days.flatMap((day, index) => {
    if (day.index === null) {
      return [];
    }
    const net = formatReturn(returnToDate(day.index));
    const gross = day.grossIndex === null ? null : formatReturn(returnToDate(day.grossIndex));
    return [
      {
        date: day.date,
        value: returnToDate(day.index),
        bridgedBefore: index > 0 && performance.days[index - 1].index === null,
        lines: gross ? [`Before advisory fees ${gross}`] : [],
        valueText: `${day.date}: ${net} after advisory fees${gross ? `, ${gross} before advisory fees` : ""}`,
      },
    ];
  });

  const last = days[days.length - 1];
  const viewSwitch = hasReturn ? (
    <SegmentedField
      id={`view-${performance.from}`}
      label="View"
      hideLabel
      value={shown}
      options={[
        { value: "value", label: "Value" },
        { value: "return", label: "Return" },
      ]}
      onChange={(next) => setView(next as "value" | "return")}
    />
  ) : null;

  if (!last) {
    return null;
  }
  const figures = (
    <FiguresTable performance={performance} decimalPlaces={decimalPlaces} reasonOf={reasonOf} dateHref={dateHref} />
  );

  return shown === "value" ? (
    <ValueChart
      title={`${title}, value`}
      currency={performance.currency}
      decimalPlaces={decimalPlaces}
      points={valuePoints}
      header={{
        label: `Value on ${last.date}`,
        value: money(last.value!),
        note: last.complete ? undefined : `The value of ${last.date} is incomplete.`,
        action: viewSwitch,
      }}
      reference={referenceName}
      figures={figures}
    />
  ) : (
    <ValueChart
      title={`${title}, return`}
      currency={performance.currency}
      decimalPlaces={decimalPlaces}
      points={returnPoints}
      kind="return"
      header={{
        label: `Return since ${performance.from}, after advisory fees`,
        value: figure(performance.timeWeighted?.net.returnPercent ?? null),
        action: viewSwitch,
      }}
      figures={figures}
    />
  );
}

/** A return with a sign and two decimals, or "Not available". */
function figure(value: number | null): string {
  return value === null ? "Not available" : formatReturn(value);
}

/** RT9: one table for both views, oldest day first. */
function FiguresTable({
  performance,
  decimalPlaces,
  reasonOf,
  dateHref,
}: {
  performance: Performance & { days: Day[] };
  decimalPlaces?: number;
  reasonOf: (day: Day) => string;
  dateHref?: (date: string) => string;
}) {
  const amount = (value: number | null) => (value === null ? "Not available" : formatAmount(value, decimalPlaces));
  const unlessZero = (value: number | null) => (value === 0 ? "" : amount(value));
  let previousIndexed: string | null = null;
  const notes = performance.days.map((day) => {
    let note = "";
    if (!day.complete) {
      note = reasonOf(day);
    } else if (day.status === "Bridged" && previousIndexed) {
      note = `Across ${dayNumber(day.date) - dayNumber(previousIndexed)} days`;
    } else if (day.status === "NoCapital") {
      note = "Nothing invested";
    }
    if (day.index !== null) {
      previousIndexed = day.date;
    }
    return note;
  });

  return (
    <Table aria-label={title}>
      <TableHeader>
        <TableRow>
          <TableHead>Date</TableHead>
          <TableHead numeric>Value</TableHead>
          <TableHead numeric>{referenceName}</TableHead>
          <TableHead numeric>Money in</TableHead>
          <TableHead numeric>Money out</TableHead>
          <TableHead numeric>Advisory fee</TableHead>
          <TableHead numeric>Return to date</TableHead>
          <TableHead>Note</TableHead>
        </TableRow>
      </TableHeader>
      <TableBody>
        {performance.days.map((day, index) => (
          <TableRow key={day.date}>
            <TableCell>
              {dateHref ? (
                <Link to={dateHref(day.date)} className="underline underline-offset-4">
                  {day.date}
                </Link>
              ) : (
                day.date
              )}
            </TableCell>
            <TableCell numeric>{amount(day.value)}</TableCell>
            <TableCell numeric>{amount(day.contributed)}</TableCell>
            <TableCell numeric>{unlessZero(day.moneyIn)}</TableCell>
            <TableCell numeric>{unlessZero(day.moneyOut)}</TableCell>
            <TableCell numeric>{unlessZero(day.advisoryFee)}</TableCell>
            <TableCell numeric>{day.index === null ? "—" : formatReturn(returnToDate(day.index))}</TableCell>
            <TableCell>{notes[index]}</TableCell>
          </TableRow>
        ))}
      </TableBody>
    </Table>
  );
}

/** The sentences of a status that left a figure out (adviser-portal-performance "No return"), with the opening day. */
function noReturnSentence(status: string, openingDay: string, to: string): string | null {
  switch (status) {
    case "OpeningIncomplete":
      return `No return is given: the value of ${openingDay}, the day before the period, is incomplete.`;
    case "ClosingIncomplete":
      return `No return is given: the value of ${to}, the last day of the period, is incomplete.`;
    case "FlowNotValued":
      return "No return is given: a payment in or out could not be valued. The figures of the chart show its day as not available.";
    case "NoCapital":
      return "No return is given: nothing was invested in this period.";
    case "NoSolution":
      return "No money-weighted return is given: no rate fits the payments of this period.";
    default:
      return null;
  }
}

/** RT10–RT12: the period, the four returns, the amounts they come from and the notes. */
function ReturnCard({
  performance,
  decimalPlaces,
  accountCurrency,
}: {
  performance: Performance;
  decimalPlaces?: number;
  accountCurrency?: boolean;
}) {
  const from = performance.from!;
  const to = performance.to!;
  const openingDay = addDays(from, -1);
  const money = (value: number | null | undefined) =>
    value === null || value === undefined ? "Not available" : formatMoney(value, performance.currency, decimalPlaces);
  const tw = performance.timeWeighted;
  const mw = performance.moneyWeighted;
  const annualised = (performance.dayCount ?? 0) > 365;
  const reported: string[] = [tw?.status, mw?.net.status, mw?.gross.status].filter(
    (status): status is NonNullable<typeof status> => status !== undefined,
  );
  const statuses = reported.filter((status, index) => status !== "Ok" && reported.indexOf(status) === index);
  const sentences = statuses
    .map((status) => noReturnSentence(status, openingDay, to))
    .filter((sentence): sentence is string => sentence !== null);
  const amounts = performance.amounts;
  const unlinked = tw?.unlinkedGain ?? 0;
  type Row = [string, number | null | undefined, number | null | undefined];
  const yearly = (row: Row): Row[] => (annualised ? [row] : []);
  const rows: Row[] = [
    ["Time-weighted return", tw?.net.returnPercent, tw?.gross.returnPercent],
    ...yearly(["a year", tw?.net.annualisedPercent, tw?.gross.annualisedPercent]),
    ["Money-weighted return", mw?.net.returnPercent, mw?.gross.returnPercent],
    ...yearly(["a year", mw?.net.annualisedPercent, mw?.gross.annualisedPercent]),
  ];

  return (
    <Card>
      <CardContent className="flex flex-col gap-3">
        <h3 className="text-sm font-semibold">Return</h3>
        <p className="text-sm tabular-nums">{`${from} to ${to}, ${performance.dayCount} days`}</p>
        <Table>
          <TableHeader>
            {/* The card is a third of the section from lg: the headers and the names wrap, so that both columns fit. */}
            <TableRow>
              <TableHead className="whitespace-normal" />
              <TableHead numeric className="whitespace-normal">
                After advisory fees
              </TableHead>
              <TableHead numeric className="whitespace-normal">
                Before advisory fees
              </TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {rows.map(([label, net, gross], index) => (
              <TableRow key={`${label}-${index}`}>
                <TableCell className={label === "a year" ? "pl-4 whitespace-normal text-muted-foreground" : "whitespace-normal"}>
                  {label}
                </TableCell>
                <TableCell numeric>{figure(net ?? null)}</TableCell>
                <TableCell numeric>{figure(gross ?? null)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
        {tw?.approximate ? (
          <Muted>
            {`Approximate: ${tw.bridgedDays} ${tw.bridgedDays === 1 ? "day" : "days"} could not be used as a value. The time-weighted return across them is worked out in one step.`}
          </Muted>
        ) : null}
        {sentences.map((sentence) => (
          <Muted key={sentence}>{sentence}</Muted>
        ))}
        <Amounts
          rows={[
            [from === performance.firstDay ? "Value at the start" : `Value at the start (${openingDay})`, money(performance.startValue)],
            ["Money in", money(amounts?.moneyIn)],
            ["Money out", money(amounts?.moneyOut)],
            ["Gain", money(amounts?.gain)],
            [`Value at the end (${to})`, money(performance.endValue)],
          ]}
        />
        <Amounts
          divided
          rows={[
            ["Advisory fees", money(amounts?.advisoryFees)],
            ["Gain before advisory fees", money(amounts?.gainBeforeAdvisoryFees)],
          ]}
        />
        {unlinked !== 0 ? (
          <Muted>{`${money(unlinked)} was earned on days on which nothing was invested. It is in the gain and in no time-weighted return.`}</Muted>
        ) : null}
        <div className="flex flex-col gap-1 text-xs text-muted-foreground">
          {accountCurrency ? <p>{`In ${performance.currency}, the currency of the account.`}</p> : null}
          <p>
            After the costs of buying and selling, and before the Customer's own tax. Income counts when it is paid and
            an advisory fee when it is collected.
          </p>
        </div>
      </CardContent>
    </Card>
  );
}

/** A list of a label and an amount; the second group of the card sits under a rule. */
function Amounts({ rows, divided }: { rows: [string, string][]; divided?: boolean }) {
  return (
    <dl data-slot="amounts" className={`flex flex-col gap-1 text-sm ${divided ? "border-t border-border pt-3" : ""}`}>
      {rows.map(([label, value]) => (
        <div key={label} data-slot="amount" className="flex flex-wrap justify-between gap-x-4">
          <dt className="text-muted-foreground">{label}</dt>
          <dd className="tabular-nums">{value}</dd>
        </div>
      ))}
    </dl>
  );
}
