import { type FormEvent, useState } from "react";
import { Link, useSearchParams } from "react-router";
import { DetailGrid, DetailItem, KeyFigure, Messages, Muted, recordLinkClass, Section, TextField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { problemsOf } from "@/features/dueDiligence/problems";
import { Filter } from "@/features/fundTax/filters";
import { type FundReturn, type ReturnFigure, type ReturnPrice, useGetFundReturnQuery } from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { noTaxFigureWords, percentText } from "@/features/fundUpdates/fundUpdateText";
import { PricingErrorSentences } from "@/features/fundUpdates/PricingErrorSentences";
import { formatUnitPrice } from "@/features/managedFunds/fundText";
import type { ManagedFundUnit } from "@/features/managedFunds/managedFundsApi";
import { formatAmount } from "@/shared/format/money";

/** The percentages of the tab have the 4 decimals of the read. */
const figureText = (percent: number) => percentText(percent, 4);

/** The dates of the address. What is typed is read only after "Show". */
function Period({ unit, messages }: { unit: ManagedFundUnit; messages: Record<string, string[]> }) {
  const [params, setParams] = useSearchParams();
  const [from, setFrom] = useState(params.get("from") ?? "");
  const [to, setTo] = useState(params.get("to") ?? "");

  function onSubmit(event: FormEvent) {
    event.preventDefault();
    setParams({ ...(from ? { from } : {}), ...(to ? { to } : {}) });
  }

  return (
    <form className="flex flex-col gap-2" onSubmit={onSubmit}>
      {/* Aligned at the top, so that the button stays beside the fields while one of them shows a message under it. */}
      <div className="flex flex-wrap items-start gap-3">
        <Filter messages={messages.From}>
          <TextField id="returns-from" width="short" type="date" label="From" value={from} onChange={(event) => setFrom(event.target.value)} />
        </Filter>
        <Filter messages={messages.To}>
          <TextField
            id="returns-to" width="short" type="date" label="To" max={unit.dealtThrough ?? undefined} value={to}
            onChange={(event) => setTo(event.target.value)}
          />
        </Filter>
        <Button type="submit" variant="outline" className="sm:mt-[calc(0.75rem*1.375+0.5rem)]">Show</Button>
      </div>
      <Muted>With no dates: from the day after the first price day to the last day the fund is dealt for.</Muted>
    </form>
  );
}

function PriceOf({ price: { date, price }, currency }: { price: ReturnPrice; currency: string }) {
  const { fund } = useFundUpdatesPage();
  return (
    <span className="break-normal">
      {`${formatUnitPrice(price)} ${currency}, the price of `}
      <Link to={`/managed-funds/${fund.id}/unit-prices/${date}`} className={recordLinkClass}>{date}</Link>
    </span>
  );
}

function Figure({ label, figure: { returnPercent, annualisedPercent } }: { label: string; figure: ReturnFigure }) {
  return (
    <KeyFigure label={label} value={figureText(returnPercent)}>
      {annualisedPercent === null ? null : <p className="text-sm">{`${figureText(annualisedPercent)} a year`}</p>}
    </KeyFigure>
  );
}

/** UP24: the return of the model unit holder, or why there is none. */
function AfterTax({ afterTax, currency }: { afterTax: FundReturn["afterTax"]; currency: string }) {
  if (afterTax.status !== "Ok") {
    return <Muted>{noTaxFigureWords[afterTax.status] ?? afterTax.status}</Muted>;
  }
  return (
    <>
      <Figure label="Return of the period" figure={{ returnPercent: afterTax.returnPercent!, annualisedPercent: afterTax.annualisedPercent }} />
      {afterTax.taxFrom ? <p className="text-sm">{`Tax is counted from ${afterTax.taxFrom}.`}</p> : null}
      {afterTax.incompleteDays > 0 ? (
        <p className="text-sm">
          {`The income of ${afterTax.incompleteDays} day(s) could not be worked out in full, so the tax counted is too low.`}
        </p>
      ) : null}
      <Muted>
        {`Worked out for a model unit holder: one unit held from the start of the period and taxed at 28%. It is nobody on the unit register, and no customer need have this return. At the end of the period the holder has ${formatAmount(afterTax.unitsAtEnd!, 12)} units, and ${formatAmount(afterTax.accruedTax!, 12)} ${currency} of tax that is not taken as units yet.`}
      </Muted>
    </>
  );
}

function ReturnOfPeriod({ data }: { data: FundReturn }) {
  const { fund } = useFundUpdatesPage();
  return (
    <>
      <div className="flex flex-col gap-3">
        <Card>
          <CardContent>
            <DetailGrid>
              <DetailItem label="Period">{`${data.from} to ${data.to}, ${data.dayCount} days`}</DetailItem>
              <DetailItem label="Opening price"><PriceOf price={data.opening} currency={data.currency} /></DetailItem>
              <DetailItem label="Closing price"><PriceOf price={data.closing} currency={data.currency} /></DetailItem>
            </DetailGrid>
          </CardContent>
        </Card>
        <Muted>A return reads published unit prices only. For a day with no price it reads the last price published before that day.</Muted>
      </div>
      <Section title="Before tax">
        <Figure label="Return of the period" figure={data.beforeTax} />
        <Muted>The change of the unit price. It is after every fund charge and before the tax of every unit holder.</Muted>
      </Section>
      <Section title="After tax">
        <AfterTax afterTax={data.afterTax} currency={data.currency} />
      </Section>
      {data.pricingErrors.length > 0 ? (
        <Section title="Pricing errors">
          <PricingErrorSentences fundId={fund.id} errors={data.pricingErrors} />
        </Section>
      ) : null}
    </>
  );
}

function Returns({ unit }: { unit: ManagedFundUnit }) {
  const { fund } = useFundUpdatesPage();
  const [params] = useSearchParams();
  const [from, to] = [params.get("from") ?? undefined, params.get("to") ?? undefined];
  // The return of the dates asked for now: that of the dates before them is not shown beside a refusal.
  const { currentData: data, error } = useGetFundReturnQuery({ fundId: fund.id, from, to }, { refetchOnMountOrArgChange: true });
  const problems = error ? problemsOf(error, ["From", "To"]) : null;
  return (
    <div className="flex flex-col gap-6">
      <Period unit={unit} messages={problems?.fields ?? {}} />
      <Messages messages={problems?.general ?? []} />
      {data?.status === "Ok" ? (
        <ReturnOfPeriod data={data} />
      ) : data ? (
        <div className="flex flex-col gap-1 text-sm">
          <Muted>This fund has no return yet: it has no unit price, or it is not dealt through a day after its first price day.</Muted>
          {data.firstPriceDay ? <p>{`First price day ${data.firstPriceDay}`}</p> : null}
          {data.dealtThrough ? <p>{`Dealt through ${data.dealtThrough}`}</p> : null}
        </div>
      ) : problems ? null : <Muted>Loading…</Muted>}
    </div>
  );
}

/** adviser-portal-fund-update "Returns" (UP22 to UP24): the return of the fund over a period, before and after tax. It is one return and
 * not a series, so the tab draws no chart. */
export function FundReturnsTab() {
  const { fund } = useFundUpdatesPage();
  return fund.unit ? <Returns unit={fund.unit} /> : <Muted>This fund has no unit, so it has no return.</Muted>;
}
