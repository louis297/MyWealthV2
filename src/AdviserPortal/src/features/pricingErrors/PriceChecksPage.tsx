import { type FormEvent, useState } from "react";
import { Link, useNavigate, useSearchParams } from "react-router";
import { Muted, recordLinkClass, Section, StatusBadge, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { noProblems, problemsOf, type Problems } from "@/features/dueDiligence/problems";
import { FormPart } from "@/features/managedFunds/formParts";
import { formatUnitPrice, useMoney } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import type { ManagedFundUnit } from "@/features/managedFunds/managedFundsApi";
import { NoUnit } from "@/features/managedFunds/NoUnit";
import { basisWords } from "@/features/managedFunds/unitPriceText";
import { type UnitPriceCheck, useGetUnitPriceChecksQuery } from "@/features/pricingErrors/pricingErrorsApi";
import { canBeInAnError, differenceText, differs, isDealt, notDealtSentence } from "@/features/pricingErrors/pricingErrorText";
import { Threshold } from "@/features/pricingErrors/Threshold";
import { addDays } from "@/shared/time/days";

/** fund-pricing-errors R7: a check covers at most 31 days, so the last day is at most 30 days after the first. */
const daysAfterTheFirst = 30;

/** PE3: what the server would refuse, in its words. */
function refusalsOf(from: string, to: string): Problems {
  const fields: Record<string, string[]> = {};
  if (!from) {
    fields.From = ["From must be a date as yyyy-MM-dd."];
  }
  if (!to) {
    fields.To = ["To must be a date as yyyy-MM-dd."];
  }
  if (from && to && from > to) {
    fields.From = ["From must not be after To."];
  } else if (from && to && to > addDays(from, daysAfterTheFirst)) {
    fields.To = ["A check covers at most 31 days."];
  }
  return { fields, general: [] };
}

function RangeForm({
  start,
  refused,
  busy,
  onCheck,
}: {
  start: { from: string; to: string };
  refused: Problems;
  busy: boolean;
  onCheck: (from: string, to: string) => void;
}) {
  const [from, setFrom] = useState(start.from);
  const [to, setTo] = useState(start.to);
  const [own, setOwn] = useState<Problems | null>(null);
  const { fields, general } = own ?? refused;

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    const refusals = refusalsOf(from, to);
    const isRefused = Object.keys(refusals.fields).length > 0;
    setOwn(isRefused ? refusals : null);
    if (!isRefused) {
      onCheck(from, to);
    }
  }

  return (
    <form className="flex flex-col gap-2" onSubmit={onSubmit} noValidate>
      <div className="flex flex-wrap items-start gap-4">
        <FormPart messages={fields.From}>
          <TextField id="price-check-from" width="short" type="date" label="From" value={from} onChange={(event) => setFrom(event.target.value)} />
        </FormPart>
        <FormPart messages={fields.To}>
          <TextField id="price-check-to" width="short" type="date" label="To" value={to} onChange={(event) => setTo(event.target.value)} />
        </FormPart>
        <Button type="submit" className="sm:mt-[calc(0.75rem*1.375+0.5rem)]" disabled={busy}>Check</Button>
      </div>
      {general.map((message) => <p key={message} className="text-sm text-destructive">{message}</p>)}
    </form>
  );
}

/** What the check of a day found. */
function Result({ check, base, note }: { check: UnitPriceCheck; base: string; note: string | null }) {
  const isWaiting = check.reachesThreshold === true && check.pricingErrorId === null;
  const words = !check.complete ? "Could not be checked in full" : differs(check) ? "Differs" : "Same price";
  return (
    <>
      {differs(check) && isWaiting ? <StatusBadge status={words} tone="attention" /> : <span className="block">{words}</span>}
      {note ? <span className="block text-xs text-muted-foreground">{note}</span> : null}
      {check.pricingErrorId ? <Link to={`${base}/pricing-errors/${check.pricingErrorId}`} className={recordLinkClass}>Pricing error</Link> : null}
    </>
  );
}

function Checks({ checks, unit }: { checks: UnitPriceCheck[]; unit: ManagedFundUnit }) {
  const { base, mayChange } = useFundPage();
  const { amount } = useMoney();
  const navigate = useNavigate();
  const [ticked, setTicked] = useState<string[]>([]);
  const isOffered = (check: UnitPriceCheck) => mayChange && canBeInAnError(check);
  const mayTick = checks.some((check) => isOffered(check) && isDealt(unit, check.date));

  return (
    <>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Price check">
            <TableHeader>
              <TableRow>
                <TableHead />
                <TableHead>Pricing day</TableHead>
                <TableHead>Basis</TableHead>
                <TableHead numeric>Published price</TableHead>
                <TableHead numeric>Checked price</TableHead>
                <TableHead numeric>Difference</TableHead>
                <TableHead numeric>Threshold</TableHead>
                <TableHead numeric>Net asset value used</TableHead>
                <TableHead numeric>Checked net asset value</TableHead>
                <TableHead>Result</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {checks.map((check) => (
                <TableRow key={check.date}>
                  <TableCell>
                    {isOffered(check) && isDealt(unit, check.date) ? (
                      <input
                        type="checkbox"
                        className="size-4 accent-primary"
                        aria-label={`Tick ${check.date}`}
                        checked={ticked.includes(check.date)}
                        onChange={(event) =>
                          setTicked(event.target.checked ? [...ticked, check.date] : ticked.filter((date) => date !== check.date))}
                      />
                    ) : null}
                  </TableCell>
                  <TableCell>
                    <Link to={`${base}/price-checks/${check.date}`} className={recordLinkClass}>{check.date}</Link>
                  </TableCell>
                  <TableCell className="min-w-48 whitespace-normal">
                    {basisWords[check.basis] ?? check.basis}
                    {check.basis === "StatedValue" ? (
                      <span className="block text-xs text-muted-foreground">
                        Priced from a value stated by a person. The check values the books and does not know that figure.
                      </span>
                    ) : null}
                  </TableCell>
                  <TableCell numeric>{formatUnitPrice(check.publishedPrice)}</TableCell>
                  <TableCell numeric>{check.checkedPrice === null ? null : formatUnitPrice(check.checkedPrice)}</TableCell>
                  <TableCell numeric>{check.differencePercent === null ? null : differenceText(check.differencePercent)}</TableCell>
                  <TableCell numeric><Threshold percent={check.thresholdPercent} reaches={check.reachesThreshold} /></TableCell>
                  <TableCell numeric>{amount(check.pricedNetAssetValue, check.currency)}</TableCell>
                  <TableCell numeric>{amount(check.checkedNetAssetValue, check.currency)}</TableCell>
                  <TableCell>
                    <Result check={check} base={base} note={isOffered(check) && !isDealt(unit, check.date) ? notDealtSentence(check.date) : null} />
                  </TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      {mayTick ? (
        <div>
          <Button
            type="button"
            disabled={ticked.length === 0}
            onClick={() => void navigate(`${base}/pricing-errors/new?days=${[...ticked].sort().join(",")}`)}
          >
            Record a pricing error for the ticked days
          </Button>
        </div>
      ) : null}
    </>
  );
}

function RangeCheck({ unit }: { unit: ManagedFundUnit }) {
  const { fund } = useFundPage();
  const [params, setParams] = useSearchParams();
  const [from, to] = [params.get("from") ?? "", params.get("to") ?? ""];
  const isAsked = from !== "" && to !== "";
  // A check is worked out when it is asked for, so nothing of an earlier one is shown for it.
  const { currentData, error, isFetching, refetch } = useGetUnitPriceChecksQuery(
    { fundId: fund.id, from, to },
    { skip: !isAsked, refetchOnMountOrArgChange: true },
  );
  const last = unit.pricedThrough;
  const start = isAsked ? { from, to } : { from: last ? addDays(last, -daysAfterTheFirst) : "", to: last ?? "" };

  function onCheck(nextFrom: string, nextTo: string) {
    if (nextFrom === from && nextTo === to) {
      void refetch();
    } else {
      setParams({ from: nextFrom, to: nextTo });
    }
  }

  return (
    <>
      <RangeForm
        key={`${start.from} ${start.to}`} start={start} busy={isFetching} onCheck={onCheck}
        refused={isAsked && error && !isFetching ? problemsOf(error, ["From", "To"]) : noProblems}
      />
      {!isAsked || (error && !isFetching) ? null : isFetching || !currentData ? (
        <Muted>Loading…</Muted>
      ) : currentData.items.length === 0 ? (
        <Muted>
          No day of this range has a price that was worked out from a value: a day with no published price, or with the launch price, has no check.
        </Muted>
      ) : (
        <Checks checks={currentData.items} unit={unit} />
      )}
    </>
  );
}

/** adviser-portal-fund-pricing-errors "The price check" (PE3 to PE5). */
export function PriceChecksPage() {
  const { fund } = useFundPage();
  if (!fund.unit) {
    return <NoUnit />;
  }
  return (
    <Section title="Price check">
      <Muted>
        A price check works a past pricing day out again as the books stand now, and shows the result beside the published price. It
        writes nothing and changes no price.
      </Muted>
      <RangeCheck unit={fund.unit} />
      <Muted>
        A check sees what changed the value of a past day after it was stored: a split, a consolidation or a bonus entered late, a
        price or an exchange rate that was missing, a dividend entered late. It does not see a mistake that the books still hold: a
        booking made late, a close of the data vendor that was wrong, a fund charge accrued on a wrong value. A check with no
        difference does not show that a price was right, and a pricing error can be recorded whatever a check says.
      </Muted>
    </Section>
  );
}
