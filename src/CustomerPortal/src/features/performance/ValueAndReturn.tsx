import type { ReactNode } from "react";
import { KeyFigure, KeyFigureNote, Muted } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { Performance } from "@/features/performance/performanceApi";
import { type PeriodChoice, periodChoices } from "@/features/performance/periods";
import { type ChartPoint, ValueChart } from "@/shared/components/ValueChart";
import { formatMoney } from "@/shared/format/money";
import { formatReturn } from "@/shared/format/percent";
import { addDays } from "@/shared/time/days";

// customer-portal-performance: the parts of the section "Value and return" of an account and of the card "Held on
// platform over time" of the Dashboard. The page works out no figure and adds no amounts up (C98).

const incompleteWords = "Some holdings could not be valued on this day.";

/** The four periods, each a button with `aria-pressed`, at the right of the title. */
export function PeriodButtons({
  choice,
  onChoose,
  enabled = () => true,
}: {
  choice: PeriodChoice;
  onChoose: (choice: PeriodChoice) => void;
  enabled?: (choice: PeriodChoice) => boolean;
}) {
  return (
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
  );
}

/** C90: the chart in the form it has, drawn from the days of the read, with the money in and out of each day. */
export function PerformanceChart({
  title,
  performance,
  dateHref,
}: {
  title: string;
  performance: Performance;
  dateHref?: (date: string) => string;
}) {
  const points: ChartPoint[] = performance.days
    .filter((day) => day.value !== null)
    .map((day) => ({
      date: day.date,
      value: day.value!,
      incomplete: day.complete ? null : incompleteWords,
      moneyIn: day.moneyIn,
      moneyOut: day.moneyOut,
    }));
  return <ValueChart title={title} currency={performance.currency} points={points} dateHref={dateHref} flows />;
}

/** A return with a sign and two decimals, or "Not available". */
function figure(value: number | null | undefined): string {
  return value === null || value === undefined ? "Not available" : formatReturn(value);
}

/** The sentence of a status that left a figure out, and whether "Another period may have one" follows it (C95). */
function noReturn(status: string, openingDay: string, to: string): { sentence: string; another: boolean } | null {
  switch (status) {
    case "OpeningIncomplete":
      return {
        sentence: `No return can be shown for this period: the value of ${openingDay}, the day before it starts, is not complete.`,
        another: true,
      };
    case "ClosingIncomplete":
      return { sentence: `No return can be shown for this period: the value of ${to}, its last day, is not complete.`, another: true };
    case "FlowNotValued":
      return { sentence: "No return can be shown for this period: a payment in or out could not be valued.", another: true };
    case "NoCapital":
      return { sentence: "No return can be shown for this period: nothing was invested in it.", another: false };
    case "NoSolution":
      return { sentence: "No money-weighted return can be shown for this period.", another: false };
    default:
      return null;
  }
}

/**
 * C91, C93–C95: "Your return": the key figure, the two returns with their sentences, why a figure is not there, the
 * amounts and the notes. A card of its own on the page of an account; a block in the card of the Dashboard.
 */
export function YourReturn({
  performance,
  card,
  notes,
}: {
  performance: Performance;
  /** On the page of an account it is a card under the chart. */
  card?: boolean;
  /** The notes of its place, after the two that every "Your return" has. */
  notes: string[];
}) {
  const from = performance.from!;
  const to = performance.to!;
  const openingDay = addDays(from, -1);
  const money = (value: number | null | undefined) =>
    value === null || value === undefined ? "Not available" : formatMoney(value, performance.currency);
  const tw = performance.timeWeighted;
  const mw = performance.moneyWeighted;
  const annualised = (performance.dayCount ?? 0) > 365;
  const reported: string[] = [tw?.status, mw?.net.status, mw?.gross.status].filter(
    (status): status is NonNullable<typeof status> => status !== undefined,
  );
  const reasons = reported
    .filter((status, index) => status !== "Ok" && reported.indexOf(status) === index)
    .map((status) => noReturn(status, openingDay, to))
    .filter((reason): reason is { sentence: string; another: boolean } => reason !== null);
  const amounts = performance.amounts;

  type Row = { name: string; sentence?: string; net: number | null | undefined; gross: number | null | undefined; yearly?: boolean };
  const rows: Row[] = [
    {
      name: "Time-weighted return",
      sentence: "The return of the investments, whatever was paid in or taken out.",
      net: tw?.net.returnPercent,
      gross: tw?.gross.returnPercent,
    },
    ...(annualised ? [{ name: "a year", net: tw?.net.annualisedPercent, gross: tw?.gross.annualisedPercent, yearly: true }] : []),
    {
      name: "Money-weighted return",
      sentence: "The return your own money earned. It counts when each amount was paid in or taken out.",
      net: mw?.net.returnPercent,
      gross: mw?.gross.returnPercent,
    },
    ...(annualised ? [{ name: "a year", net: mw?.net.annualisedPercent, gross: mw?.gross.annualisedPercent, yearly: true }] : []),
  ];

  const body = (
    <div className="flex flex-col gap-4">
      <h3 className="text-base font-semibold">Your return</h3>
      <div data-slot="key-figure">
        <KeyFigure label="Return after advisory fees" value={figure(tw?.net.returnPercent)}>
          <KeyFigureNote>{`${from} to ${to}, ${performance.dayCount} days`}</KeyFigureNote>
        </KeyFigure>
      </div>
      <Table>
        <TableHeader>
          {/* The headers wrap, so that both columns fit a narrow window. */}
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
          {rows.map((row, index) => (
            <TableRow key={`${row.name}-${index}`}>
              <TableCell className={row.yearly ? "pl-4 text-muted-foreground" : "whitespace-normal"}>
                {row.name}
                {row.sentence ? <p className="text-[0.8125rem] text-muted-foreground">{row.sentence}</p> : null}
              </TableCell>
              <TableCell numeric>{figure(row.net)}</TableCell>
              <TableCell numeric>{figure(row.gross)}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
      {tw?.approximate ? (
        <Muted>
          {`Approximate: ${tw.bridgedDays} ${tw.bridgedDays === 1 ? "day" : "days"} could not be fully valued. The time-weighted return across them is worked out in one step.`}
        </Muted>
      ) : null}
      {reasons.map((reason) => (
        <Muted key={reason.sentence}>{reason.sentence}</Muted>
      ))}
      {reasons.some((reason) => reason.another) ? (
        <Muted>Another period may have one. If it does not, contact your adviser.</Muted>
      ) : null}
      <Amounts
        rows={[
          [from === performance.firstDay ? "Value at the start" : `Value at the start (${openingDay})`, money(performance.startValue)],
          ["Money in", money(amounts?.moneyIn)],
          ["Money out", money(amounts?.moneyOut)],
          ["Gain", money(amounts?.gain)],
          [`Value at the end (${to})`, money(performance.endValue)],
        ]}
      />
      <Amounts divided rows={[["Advisory fees", money(amounts?.advisoryFees)]]} />
      <div className="flex flex-col gap-1 text-[0.8125rem] text-muted-foreground">
        <p>
          Both returns are after the costs of buying and selling, and before your own tax. Income counts when it is paid
          and an advisory fee when it is collected.
        </p>
        <p>Past returns are no guarantee of future returns.</p>
        {notes.map((note) => (
          <p key={note}>{note}</p>
        ))}
      </div>
    </div>
  );

  return card ? (
    <Card>
      <CardContent>{body}</CardContent>
    </Card>
  ) : (
    body
  );
}

/** A list of a label and an amount; the second group sits under a rule. */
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

/** The body of a section while its read is loading or has failed. */
export function ReadState({ loading, failed }: { loading: boolean; failed: boolean }): ReactNode {
  if (failed) {
    return <Muted>The value and the return could not be read.</Muted>;
  }
  return loading ? <Muted>Loading…</Muted> : null;
}
