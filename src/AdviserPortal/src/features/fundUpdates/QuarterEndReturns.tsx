import type { ReactNode } from "react";
import { Link } from "react-router";
import { DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import type { FundUpdateFigures, PeriodReturn } from "@/features/fundUpdates/fundUpdatesApi";
import { useFundUpdatesPage } from "@/features/fundUpdates/FundUpdatesPage";
import { noTaxFigureWords, percentText } from "@/features/fundUpdates/fundUpdateText";
import { useMoney } from "@/features/managedFunds/fundText";
import { formatMoney } from "@/shared/format/money";

// adviser-portal-fund-update "The figures" (UP12, UP13), in the order of the document. Every figure is a field of the read.

/** A percentage of a quarter end has the 2 decimals of the read. */
export const quarterPercent = (percent: number) => percentText(percent, 2);
const afterTaxText = (percent: number | null) => (percent === null ? "Not worked out" : quarterPercent(percent));

/** Something of a section left an asset out. It waits for nobody, so it has no tone of its own. */
function Incomplete() {
  return <span className="ml-2 text-xs font-normal text-muted-foreground">Incomplete</span>;
}

/** The title of a section of figures, with "Incomplete" beside it while an asset is left out. */
export const figuresTitle = (title: string, complete: boolean): ReactNode => (complete ? title : <>{title} <Incomplete /></>);

export function TableCard({ children }: { children: ReactNode }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">{children}</CardContent>
    </Card>
  );
}

function FundValues({ fund, currency, quarterEnd }: { fund: FundUpdateFigures["fund"]; currency: string; quarterEnd: string }) {
  const { fund: { id } } = useFundUpdatesPage();
  const { money } = useMoney();
  return (
    <Section title="The fund">
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Total value of the fund">{formatMoney(fund.totalValue, currency)}</DetailItem>
            <DetailItem label="Net asset value">
              <Link to={`/managed-funds/${id}/valuations/${quarterEnd}`} className={recordLinkClass}>{money(fund.netAssetValue, currency)}</Link>
              {fund.valuationComplete ? null : <Incomplete />}
            </DetailItem>
            <DetailItem label="The date the fund started">{fund.startDate}</DetailItem>
            <DetailItem label="First price day">
              {fund.firstPriceDay}
              <span className="block text-xs break-normal text-muted-foreground">Every return since the fund started runs from this day.</span>
            </DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
    </Section>
  );
}

function Returns({ returns: { afterTaxStatus, taxFrom, pastYear, fiveYears } }: { returns: FundUpdateFigures["returns"] }) {
  const columns: (PeriodReturn | null)[] = fiveYears === null ? [pastYear] : [pastYear, fiveYears];
  const row = (label: string, text: (period: PeriodReturn) => string) => (
    <TableRow>
      <TableCell className="whitespace-normal">{label}</TableCell>
      {columns.map((period, place) => <TableCell key={place} numeric>{period === null ? "Not applicable" : text(period)}</TableCell>)}
    </TableRow>
  );
  return (
    <Section title="Returns">
      <TableCard>
        <Table aria-label="Returns">
          <TableHeader>
            <TableRow>
              <TableHead />
              <TableHead numeric className="py-1.5">
                Past year
                {pastYear ? <span className="block text-xs font-normal">{`${pastYear.from} to ${pastYear.to}`}</span> : null}
              </TableHead>
              {fiveYears === null ? null : <TableHead numeric className="py-1.5 whitespace-normal">Average a year over the past 5 years</TableHead>}
            </TableRow>
          </TableHeader>
          <TableBody>
            {row("After fund charges and tax", (period) => afterTaxText(period.afterTaxPercent))}
            {row("After fund charges, before tax", (period) => quarterPercent(period.beforeTaxPercent))}
            <TableRow>
              <TableCell className="whitespace-normal">Market index</TableCell>
              {columns.map((_period, place) => <TableCell key={place} numeric>Not available</TableCell>)}
            </TableRow>
          </TableBody>
        </Table>
      </TableCard>
      {pastYear === null ? <Muted>Not applicable: the fund has not existed for the whole year.</Muted> : null}
      {afterTaxStatus === "Ok" ? null : <Muted>{noTaxFigureWords[afterTaxStatus] ?? afterTaxStatus}</Muted>}
      {taxFrom ? <Muted>{`Tax is counted from ${taxFrom}.`}</Muted> : null}
    </Section>
  );
}

/** The return since the first price day, or the average of the last ten years once the fund has them. */
function SinceStart({ sinceStart, lastTenYears }: Pick<FundUpdateFigures, "sinceStart" | "lastTenYears">) {
  const figures = lastTenYears ?? sinceStart;
  if (!figures) {
    return null;
  }
  const over = lastTenYears || !sinceStart ? "" : sinceStart.annualised ? " a year" : " over the period";
  return (
    <Section title="Since the fund started">
      <p className="text-sm">
        {lastTenYears
          ? `Average a year over the last 10 years, ${lastTenYears.from} to ${lastTenYears.to}`
          : sinceStart
            ? `From the first price day, ${sinceStart.firstPriceDay}: ${sinceStart.dayCount} days`
            : null}
      </p>
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="After tax">
              {figures.afterTaxPercent === null ? afterTaxText(null) : `${quarterPercent(figures.afterTaxPercent)}${over}`}
            </DetailItem>
            <DetailItem label="Before tax">{`${quarterPercent(figures.beforeTaxPercent)}${over}`}</DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
    </Section>
  );
}

function EachYear({ years }: { years: FundUpdateFigures["yearlyReturns"] }) {
  return (
    <Section title="Each year to 31 March">
      {years.length === 0 ? <Muted>The fund has not existed for a whole year to 31 March.</Muted> : (
        <TableCard>
          <Table aria-label="Each year to 31 March">
            <TableHeader>
              <TableRow>
                <TableHead>Year to</TableHead>
                <TableHead numeric>After tax</TableHead>
                <TableHead numeric>Before tax</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {years.map((year) => (
                <TableRow key={year.yearEnd}>
                  <TableCell>{year.yearEnd}</TableCell>
                  <TableCell numeric>{afterTaxText(year.afterTaxPercent)}</TableCell>
                  <TableCell numeric>{quarterPercent(year.beforeTaxPercent)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableCard>
      )}
    </Section>
  );
}

function FundCharges({ charges, currency }: { charges: FundUpdateFigures["fundCharges"]; currency: string }) {
  const { money } = useMoney();
  const percentages: [string, number | null][] = [
    ["Total fund charges", charges.totalPercent],
    ["Total management and administration charges", charges.managementAndAdministrationPercent],
    ["Manager's basic fee", charges.managersBasicFeePercent],
    ["Other management and administration charges", charges.otherManagementAndAdministrationPercent],
    ["Total performance-based fees", charges.performanceBasedFeesPercent],
  ];
  return (
    <Section title={figuresTitle("Fund charges", charges.complete)}>
      <div className="flex flex-col gap-1 text-sm">
        <p>{`${charges.from} to ${charges.to}, ${charges.days} days`}</p>
        {charges.estimate ? <p>An estimate: the charges of this period as a rate for a year.</p> : null}
      </div>
      <Card>
        <CardContent>
          <DetailGrid>
            <DetailItem label="Average net asset value">{money(charges.averageNetAssetValue, currency)}</DetailItem>
            <DetailItem label="Management fee accrued">{formatMoney(charges.managementFee, currency, 8)}</DetailItem>
            <DetailItem label="Expenses accrued">{formatMoney(charges.expenses, currency, 8)}</DetailItem>
          </DetailGrid>
        </CardContent>
      </Card>
      <TableCard>
        <Table aria-label="Fund charges">
          <TableHeader>
            <TableRow>
              <TableHead />
              <TableHead numeric className="py-1.5 whitespace-normal">% of the average net asset value</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {percentages.map(([label, percent]) => (
              <TableRow key={label}>
                <TableCell className="whitespace-normal">{label}</TableCell>
                <TableCell numeric>{percent === null ? "Not available" : quarterPercent(percent)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </TableCard>
      <Muted>Each percentage is rounded by itself.</Muted>
    </Section>
  );
}

/** The sections about what the fund returned and charged. */
export function QuarterEndReturns({ figures, quarterEnd }: { figures: FundUpdateFigures; quarterEnd: string }) {
  return (
    <>
      <FundValues fund={figures.fund} currency={figures.currency} quarterEnd={quarterEnd} />
      <Returns returns={figures.returns} />
      <SinceStart sinceStart={figures.sinceStart} lastTenYears={figures.lastTenYears} />
      <EachYear years={figures.yearlyReturns} />
      <FundCharges charges={figures.fundCharges} currency={figures.currency} />
    </>
  );
}
