import type { ReactNode } from "react";
import { Link, useParams } from "react-router";
import { KeyFigure, Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isNotFound } from "@/features/dueDiligence/problems";
import { accruedText } from "@/features/fundCharges/fundChargeText";
import { ExchangeRate } from "@/features/managedFunds/ExchangeRate";
import { quarterName } from "@/features/fundTax/fundTaxText";
import { valuationKindWords } from "@/features/managedFunds/fundValuationText";
import { useMoney, waitsClass } from "@/features/managedFunds/fundText";
import { useFundPage } from "@/features/managedFunds/ManagedFundPage";
import { type FundValuationLine, useGetFundValuationQuery } from "@/features/managedFunds/managedFundsApi";
import { addDays } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

const lineStatusWords: Record<string, string> = {
  NoRate: "No exchange rate",
  StaleRate: "The exchange rate is too old",
};

type LineProps = { line: FundValuationLine; day: string; base: string; amount: (value: number, currency: string) => string };

/** What a line is, with the detail of its kind under it (FU13). */
function What({ line, day, base, amount }: LineProps) {
  const details: ReactNode[] = [];
  let what: ReactNode = valuationKindWords[line.kind] ?? line.kind;
  if (line.kind === "Account" && line.accountId) {
    what = <Link to={`/accounts/${line.accountId}/valuation?date=${day}`} className={recordLinkClass}>{line.accountName}</Link>;
    details.push(`Cash ${amount(line.cash ?? 0, line.currency)}, holdings ${amount(line.holdingsValue ?? 0, line.currency)}`);
    if (line.valuationComplete === false) {
      details.push(<span className={waitsClass}>{`${line.unvaluedCount ?? 0} holding(s) could not be valued`}</span>);
    }
  } else if (line.kind === "DividendReceivable") {
    details.push(
      `${line.symbol} ${line.name}, ex day ${line.exDay}`,
      `Gross ${amount(line.grossAmount ?? 0, line.currency)}, foreign tax ${amount(line.foreignTax ?? 0, line.currency)}`,
      <Link to={`/corporate-actions/${line.corporateActionId}`} className={recordLinkClass}>Corporate action</Link>,
    );
  } else if (line.dealingSettlementId) {
    // adviser-portal-fund-dealing UD27: the money of the applications or of the redemptions of a pricing day. The pricing day of a
    // compensation is the day its errors were applied on (adviser-portal-fund-pricing-errors PE34).
    details.push(
      `${line.kind === "CompensationPayable" ? "Applied on" : "Pricing day"} ${line.pricingDay}`,
      <Link to={`${base}/dealing/settlements/${line.dealingSettlementId}`} className={recordLinkClass}>Dealing settlement</Link>,
    );
  }
  if (line.pricingErrorId) {
    details.push(<Link to={`${base}/pricing-errors/${line.pricingErrorId}`} className={recordLinkClass}>Pricing error</Link>);
  }
  // adviser-portal-fund-tax FT36: the tax of a quarter names no account.
  if (line.fundTaxQuarterId && line.quarter != null && line.taxYear != null) {
    details.push(
      <Link to={`${base}/tax/quarters/${line.fundTaxQuarterId}`} className={recordLinkClass}>
        {quarterName({ quarter: line.quarter, taxYear: line.taxYear })}
      </Link>,
    );
  }
  // adviser-portal-fund-charges FC17: a charge names no account.
  if (line.kind === "ExpensePayable" && line.fundExpenseId) {
    what = (
      <Link to={`${base}/charges/expenses/${line.fundExpenseId}`} className={recordLinkClass}>
        {`${valuationKindWords.ExpensePayable}: ${line.fundExpenseName}`}
      </Link>
    );
  }
  if (line.accrued != null) {
    details.push(`Accrued ${accruedText(line.accrued)}, paid ${amount(line.paid ?? 0, line.currency)}`);
  }
  return (
    <>
      {what}
      {details.map((detail, index) => (
        <span key={index} className="block text-xs text-muted-foreground">{detail}</span>
      ))}
    </>
  );
}

function Lines({ title, lines, day, baseCurrency }: { title: string; lines: FundValuationLine[]; day: string; baseCurrency: string }) {
  const { base } = useFundPage();
  const { amount } = useMoney();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label={title}>
          <TableHeader>
            <TableRow>
              <TableHead>What</TableHead>
              <TableHead>Currency</TableHead>
              <TableHead numeric>Amount</TableHead>
              <TableHead numeric>Exchange rate</TableHead>
              <TableHead numeric>{`Value in ${baseCurrency}`}</TableHead>
              <TableHead>Status</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line, index) => (
              <TableRow key={index}>
                <TableCell className="min-w-56 whitespace-normal">
                  <What line={line} day={day} base={base} amount={amount} />
                </TableCell>
                <TableCell>{line.currency}</TableCell>
                <TableCell numeric>{amount(line.amount, line.currency)}</TableCell>
                <TableCell numeric><ExchangeRate fx={line.fx} /></TableCell>
                <TableCell numeric>{line.value === null ? "—" : amount(line.value, baseCurrency)}</TableCell>
                <TableCell className={waitsClass}>{line.status === "Counted" ? null : (lineStatusWords[line.status] ?? line.status)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** adviser-portal-managed-funds "The fund valuation of a day" (FU12 to FU14). */
export function FundValuationPage() {
  const { date = "" } = useParams();
  const { fund, base } = useFundPage();
  const { money } = useMoney();
  const { data, error } = useGetFundValuationQuery({ fundId: fund.id, date });
  const all = <Link to={`${base}/valuations`} className={recordLinkClass}>All fund valuations</Link>;

  if (isNotFound(error)) {
    return (
      <Section title={`Fund valuation of ${date}`}>
        <Muted>This day is not valued.</Muted>
        <p className="text-sm">{all}</p>
      </Section>
    );
  }
  if (!data) {
    return <Muted>{error ? "The fund valuation could not be read." : "Loading…"}</Muted>;
  }

  const beside = (day: string, words: string) => (
    <Link to={`${base}/valuations/${day}`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>{words}</Link>
  );
  // adviser-portal-fund-income FI30: a day from the first day of the tax settings through the last whose income is worked out.
  const hasIncome =
    fund.multiRatePieFrom !== null && fund.incomeThrough !== null && fund.multiRatePieFrom <= data.date && data.date <= fund.incomeThrough;
  const assets = data.lines.filter((line) => line.side === "Asset");
  const liabilities = data.lines.filter((line) => line.side === "Liability");
  return (
    <div className="flex flex-col gap-6">
      <Section
        title={`Fund valuation of ${data.date}`}
        actions={
          <div className="flex gap-2">
            {data.date > fund.startDate ? beside(addDays(data.date, -1), "Day before") : null}
            {data.date === fund.valuedThrough ? null : beside(addDays(data.date, 1), "Day after")}
          </div>
        }
      >
        <Card>
          <CardContent className="flex flex-col gap-4">
            <div className="flex flex-wrap gap-x-10 gap-y-4">
              <KeyFigure label="Assets" value={money(data.assets, data.baseCurrency)} />
              <KeyFigure label="Liabilities" value={money(data.liabilities, data.baseCurrency)} />
              <KeyFigure label="Net asset value" value={money(data.netAssetValue, data.baseCurrency)} />
            </div>
            {data.complete ? null : (
              <p className={cn("text-sm", waitsClass)}>
                {`This day is incomplete: ${data.incompleteLines} line(s) could not be counted in full. The totals leave out what could not be counted, so they are not the net asset value of the fund. The day is not worked out again.`}
              </p>
            )}
            <Muted>{`Stored ${formatInstant(data.valuedAt)}`}</Muted>
          </CardContent>
        </Card>
        <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
          {all}
          {hasIncome ? <Link to={`${base}/tax/income/${data.date}`} className={recordLinkClass}>Fund income of this day</Link> : null}
        </p>
      </Section>
      <Section title="Assets">
        {assets.length === 0 ? (
          <Muted>Nothing owned on this day.</Muted>
        ) : (
          <Lines title="Assets" lines={assets} day={data.date} baseCurrency={data.baseCurrency} />
        )}
      </Section>
      <Section title="Liabilities">
        {liabilities.length === 0 ? (
          <Muted>Nothing owed on this day.</Muted>
        ) : (
          <Lines title="Liabilities" lines={liabilities} day={data.date} baseCurrency={data.baseCurrency} />
        )}
        <Muted>Interest that the fund's bank has not paid yet is in no line.</Muted>
      </Section>
    </div>
  );
}
