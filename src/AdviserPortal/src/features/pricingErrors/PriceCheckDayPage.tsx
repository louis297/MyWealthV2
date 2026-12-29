import { useState } from "react";
import { Link, useParams } from "react-router";
import { CheckField, DetailGrid, DetailItem, Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isNotFound } from "@/features/dueDiligence/problems";
import { formatUnitPrice, useMoney } from "@/features/managedFunds/fundText";
import { valuationKindWords } from "@/features/managedFunds/fundValuationText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { basisWords } from "@/features/managedFunds/unitPriceText";
import { formatUnits } from "@/features/managedFunds/units";
import { type UnitPriceCheckLine, type UnitPriceDayCheck, useGetUnitPriceDayCheckQuery } from "@/features/pricingErrors/pricingErrorsApi";
import { canBeInAnError, differenceText, isDealt } from "@/features/pricingErrors/pricingErrorText";
import { Threshold } from "@/features/pricingErrors/Threshold";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

function Figures({ check }: { check: UnitPriceDayCheck }) {
  const { base } = useFundPage();
  const { money } = useMoney();
  const price = (value: number | null) => (value === null ? "None" : `${formatUnitPrice(value, check.priceDecimals)} ${check.currency}`);
  return (
    <Card>
      <CardContent>
        <DetailGrid>
          <DetailItem label="Published price">{price(check.publishedPrice)}</DetailItem>
          <DetailItem label="Checked price">{price(check.checkedPrice)}</DetailItem>
          <DetailItem label="Difference">{check.differencePercent === null ? "None" : differenceText(check.differencePercent)}</DetailItem>
          <DetailItem label="Threshold"><Threshold percent={check.thresholdPercent} reaches={check.reachesThreshold} /></DetailItem>
          <DetailItem label="Basis">{basisWords[check.basis] ?? check.basis}</DetailItem>
          <DetailItem label="Units on issue at the end of the day before">{formatUnits(check.unitsOnIssue)}</DetailItem>
          <DetailItem label="Net asset value used">{money(check.pricedNetAssetValue, check.currency)}</DetailItem>
          <DetailItem label="Net asset value as stored">{money(check.storedNetAssetValue, check.currency)}</DetailItem>
          <DetailItem label="Checked net asset value">{money(check.checkedNetAssetValue, check.currency)}</DetailItem>
          <DetailItem label="Checked">{formatInstant(check.checkedAt)}</DetailItem>
          {check.pricingErrorId ? (
            <DetailItem label="Pricing error">
              <Link to={`${base}/pricing-errors/${check.pricingErrorId}`} className={recordLinkClass}>Open the pricing error</Link>
            </DetailItem>
          ) : null}
        </DetailGrid>
      </CardContent>
    </Card>
  );
}

function What({ line }: { line: UnitPriceCheckLine }) {
  return (
    <>
      {valuationKindWords[line.kind] ?? line.kind}
      {line.kind === "Account" && line.accountId ? (
        <Link to={`/accounts/${line.accountId}`} className={cn(recordLinkClass, "block")}>{line.accountName}</Link>
      ) : null}
    </>
  );
}

function Lines({ check }: { check: UnitPriceDayCheck }) {
  const { amount } = useMoney();
  const [onlyDifferent, setOnlyDifferent] = useState(false);
  const value = (figure: number | null) => (figure === null ? "Not counted" : amount(figure, check.currency));
  const lines = onlyDifferent ? check.lines.filter((line) => line.difference !== 0) : check.lines;
  return (
    <Section title="Lines">
      <CheckField checked={onlyDifferent} onChange={(event) => setOnlyDifferent(event.target.checked)}>Only lines that differ</CheckField>
      <Card className="gap-0 py-0">
        <CardContent className="px-0">
          <Table aria-label="Lines">
            <TableHeader>
              <TableRow>
                <TableHead>What</TableHead>
                <TableHead>Side</TableHead>
                <TableHead>Currency</TableHead>
                <TableHead numeric>Stored amount</TableHead>
                <TableHead numeric>Checked amount</TableHead>
                <TableHead numeric>Stored value</TableHead>
                <TableHead numeric>Checked value</TableHead>
                <TableHead numeric>Difference</TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              {lines.map((line, index) => (
                <TableRow key={index}>
                  <TableCell className="min-w-48 whitespace-normal"><What line={line} /></TableCell>
                  <TableCell>{line.side}</TableCell>
                  <TableCell>{line.currency}</TableCell>
                  <TableCell numeric>{amount(line.storedAmount, line.currency)}</TableCell>
                  <TableCell numeric>{amount(line.checkedAmount, line.currency)}</TableCell>
                  <TableCell numeric>{value(line.storedValue)}</TableCell>
                  <TableCell numeric>{value(line.checkedValue)}</TableCell>
                  <TableCell numeric>{value(line.difference)}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </CardContent>
      </Card>
      <Muted>A line that was entered after the day was stored has 0 as its stored amount.</Muted>
    </Section>
  );
}

/** adviser-portal-fund-pricing-errors "The check of a day" (PE6). */
export function PriceCheckDayPage() {
  const { date = "" } = useParams();
  const { fund, base, mayChange } = useFundPage();
  const { currentData: check, error, isFetching } = useGetUnitPriceDayCheckQuery({ fundId: fund.id, date }, { refetchOnMountOrArgChange: true });
  const all = <Link to={`${base}/price-checks`} className={recordLinkClass}>All checks</Link>;

  if (isNotFound(error)) {
    return (
      <Section title={`Price check of ${date}`}>
        <Muted>This day has no check: it has no published price, or its price was the launch price.</Muted>
        <p className="text-sm">{all}</p>
      </Section>
    );
  }
  if (!check || isFetching) {
    return <Muted>{error && !isFetching ? "The price check could not be read." : "Loading…"}</Muted>;
  }
  const mayRecord = mayChange && fund.unit !== null && canBeInAnError(check) && isDealt(fund.unit, check.date);
  return (
    <div className="flex flex-col gap-6">
      <Section title={`Price check of ${check.date}`}>
        {check.complete ? null : (
          <p className="text-sm">
            The valuation of this day as it stands now leaves something out, so no price was worked out again.
          </p>
        )}
        <Figures check={check} />
        <p className="flex flex-wrap gap-4 text-sm">
          {mayRecord ? (
            <Link to={`${base}/pricing-errors/new?days=${check.date}`} className={recordLinkClass}>Record a pricing error for this day</Link>
          ) : null}
          <Link to={`${base}/unit-prices/${check.date}`} className={recordLinkClass}>The unit price of this day</Link>
          <Link to={`${base}/valuations/${check.date}`} className={recordLinkClass}>The fund valuation of this day</Link>
          {all}
        </p>
      </Section>
      <Lines check={check} />
    </div>
  );
}
