import { Link, useParams } from "react-router";
import { DetailItem, KeyFigure, KeyFigureNote, Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { isNotFound, isRefusal } from "@/features/dueDiligence/problems";
import { FundIncomeLines } from "@/features/fundTax/FundIncomeLines";
import { type FundIncome, useGetFundIncomeQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { centsText, incomeText, taxLossOfTheDay } from "@/features/fundTax/fundTaxText";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { waitsClass } from "@/features/managedFunds/fundText";
import { addDays } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** FI21, FI22: the totals of the day, with the days beside it that have an income. */
function Head({ income }: { income: FundIncome }) {
  const { fund, settings, base } = useFundTaxPage();
  const beside = (day: string, words: string) => (
    <Link to={`${base}/income/${day}`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>{words}</Link>
  );
  const isAfterFirst = settings !== null && income.date > settings.multiRatePieFrom;
  const isBeforeLast = fund.incomeThrough !== null && income.date < fund.incomeThrough;
  return (
    <Section
      title={`Fund income of ${income.date}`}
      actions={
        <div className="flex gap-2">
          {isAfterFirst ? beside(addDays(income.date, -1), "Day before") : null}
          {isBeforeLast ? beside(addDays(income.date, 1), "Day after") : null}
        </div>
      }
    >
      <Card>
        <CardContent className="flex flex-col gap-4">
          <div className="flex flex-wrap gap-x-10 gap-y-4">
            <KeyFigure label="Assessable income" value={incomeText(income.assessableIncome)} />
            <KeyFigure label="Deductions" value={incomeText(income.deductions)} />
            <KeyFigure label="Taxable amount" value={incomeText(income.taxableAmount)}>
              {income.taxableAmount < 0 ? <KeyFigureNote>{taxLossOfTheDay}</KeyFigureNote> : null}
            </KeyFigure>
          </div>
          <dl className="flex flex-wrap gap-x-10 gap-y-4 tabular-nums">
            <DetailItem label="Not income">{incomeText(income.notIncomeAmount)}</DetailItem>
            <DetailItem label="Imputation credits">{centsText(income.imputationCredits)}</DetailItem>
            <DetailItem label="Foreign tax credits">{centsText(income.foreignTaxCredits)}</DetailItem>
          </dl>
          {income.complete ? null : (
            <p className={cn("text-sm", waitsClass)}>
              {`This day is not complete: ${income.incompleteLines} line(s) could not be worked out. The totals leave out those lines and their credits, so they are not the income of the fund. The day is not worked out again.`}
            </p>
          )}
          <Muted>{`Tax year ${income.taxYear}, of ${income.daysInTaxYear} days. Worked out ${formatInstant(income.workedOutAt)}.`}</Muted>
        </CardContent>
      </Card>
      <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
        <Link to={`/managed-funds/${fund.id}/valuations/${income.date}`} className={recordLinkClass}>Fund valuation of this day</Link>
        <Link to={`${base}/income`} className={recordLinkClass}>All days</Link>
      </p>
    </Section>
  );
}

function IncomeOfDay({ date }: { date: string }) {
  const { fund, base } = useFundTaxPage();
  const { data, error } = useGetFundIncomeQuery({ fundId: fund.id, date });

  // 404 for a day with no income, 400 for an address that is not a date.
  if (isNotFound(error) || isRefusal(error)) {
    return (
      <Section title={`Fund income of ${date}`}>
        <Muted>No income is worked out for this day.</Muted>
        <p className="text-sm">
          <Link to={`${base}/income`} className={recordLinkClass}>All days</Link>
        </p>
      </Section>
    );
  }
  if (error || !data) {
    return <Muted>{error ? "The fund income could not be read." : "Loading…"}</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <Head income={data} />
      <FundIncomeLines income={data} />
    </div>
  );
}

/** adviser-portal-fund-income "The fund income of a day" (FI21 to FI29). */
export function FundIncomePage() {
  const { date = "" } = useParams();
  const { settings } = useFundTaxPage();
  return settings ? <IncomeOfDay date={date} /> : <NoTaxSettings />;
}
