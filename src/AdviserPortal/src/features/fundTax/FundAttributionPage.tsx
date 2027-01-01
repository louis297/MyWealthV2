import { Link, useParams } from "react-router";
import { DetailItem, KeyFigure, Muted, recordLinkClass, Section } from "@/components/portal";
import { buttonVariants } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isNotFound, isRefusal } from "@/features/dueDiligence/problems";
import {
  type FundAttribution,
  type FundAttributionLine,
  useGetFundAttributionLinesQuery,
  useGetFundAttributionQuery,
} from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { amountsIn, centsText, incomeText } from "@/features/fundTax/fundTaxText";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { OneAccount, useOneAccount } from "@/features/fundTax/OneAccount";
import { waitsClass } from "@/features/managedFunds/fundText";
import { formatUnits } from "@/features/managedFunds/units";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";
import { addDays } from "@/shared/time/days";
import { formatInstant } from "@/shared/time/instant";
import { cn } from "cn";

/** FT3: the figures of the day, and the days beside it that are attributed. */
function Head({ day }: { day: FundAttribution }) {
  const { fund, settings, base } = useFundTaxPage();
  const { accountId } = useOneAccount();
  const ofAccount = accountId ? `?accountId=${accountId}` : "";
  const beside = (date: string, words: string) => (
    <Link to={`${base}/attributions/${date}${ofAccount}`} className={cn(buttonVariants({ size: "sm", variant: "outline" }))}>{words}</Link>
  );
  const isAfterFirst = settings !== null && day.date > settings.multiRatePieFrom;
  const isBeforeLast = fund.attributedThrough !== null && day.date < fund.attributedThrough;
  return (
    <Section
      title={`Attribution of ${day.date}`}
      actions={
        <div className="flex gap-2">
          {isAfterFirst ? beside(addDays(day.date, -1), "Day before") : null}
          {isBeforeLast ? beside(addDays(day.date, 1), "Day after") : null}
        </div>
      }
    >
      <Card>
        <CardContent className="flex flex-col gap-4">
          <div className="flex flex-wrap gap-x-10 gap-y-4">
            <KeyFigure label="Taxable amount" value={incomeText(day.taxableAmount)} />
            <KeyFigure label="Attributed" value={incomeText(day.attributedAmount)} />
            <KeyFigure label="Not attributed" value={incomeText(day.unattributedAmount)} />
          </div>
          <dl className="flex flex-wrap gap-x-10 gap-y-4 tabular-nums">
            <DetailItem label="Units on issue at the end of the day before">{formatUnits(day.unitsOnIssue)}</DetailItem>
            <DetailItem label="Imputation credits">{centsText(day.imputationCredits)}</DetailItem>
            <DetailItem label="Foreign tax credits">{centsText(day.foreignTaxCredits)}</DetailItem>
            <DetailItem label="Lines">{day.lineCount}</DetailItem>
            <DetailItem label="Stored">{formatInstant(day.attributedAt)}</DetailItem>
          </dl>
          {day.complete ? null : (
            <p className={cn("text-sm", waitsClass)}>
              This day is not complete: the fund income of the day leaves out what the platform could not work out. The attribution shares
              the figures as they are stored. A quarter with such a day is held until a person releases it.
            </p>
          )}
          {day.unitsOnIssue === 0 ? (
            <p className="text-sm">No unit was on issue at the end of the day before, so the day has no line and the whole amount is not attributed.</p>
          ) : null}
          {day.unattributedAmount === 0 ? null : (
            <p className="text-sm">
              {`Not attributed: ${incomeText(day.unattributedAmount)}. It is what the rounding of the shares left, or the amount of a day with no unit on issue. The platform works out no tax on it.`}
            </p>
          )}
          <div>
            <Muted>{`Tax year ${day.taxYear}`}</Muted>
            <Muted>{amountsIn(fund.baseCurrency)}</Muted>
          </div>
        </CardContent>
      </Card>
      <p className="flex flex-wrap gap-x-4 gap-y-1 text-sm">
        <Link to={`${base}/income/${day.fundIncomeDate}`} className={recordLinkClass}>The fund income of this day</Link>
        <Link to={`${base}/attributions${ofAccount}`} className={recordLinkClass}>All days</Link>
      </p>
    </Section>
  );
}

function LinesTable({ lines }: { lines: FundAttributionLine[] }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Lines">
          <TableHeader>
            <TableRow>
              <TableHead>Customer</TableHead>
              <TableHead>Account</TableHead>
              <TableHead numeric>Units</TableHead>
              <TableHead numeric>Amount</TableHead>
              <TableHead numeric className="whitespace-normal">Imputation credit</TableHead>
              <TableHead numeric className="whitespace-normal">Foreign tax credit</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {lines.map((line) => (
              <TableRow key={line.accountId}>
                <TableCell>
                  <Link to={`/customers/${line.customerId}`} className={recordLinkClass}>{line.customerName}</Link>
                </TableCell>
                <TableCell>
                  <Link to={`/accounts/${line.accountId}`} className={recordLinkClass}>{line.accountName}</Link>
                </TableCell>
                <TableCell numeric>{formatUnits(line.units)}</TableCell>
                <TableCell numeric>{incomeText(line.amount)}</TableCell>
                <TableCell numeric>{incomeText(line.imputationCredit)}</TableCell>
                <TableCell numeric>{incomeText(line.foreignTaxCredit)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** FT4: who had which part of the day, or the part of the one account that the address names. */
function Lines({ date }: { date: string }) {
  const { fund } = useFundTaxPage();
  const { page, goTo } = useListParams();
  const { accountId } = useOneAccount();
  const { data, isError } = useGetFundAttributionLinesQuery({ fundId: fund.id, date, accountId, page, pageSize: 20 });
  return (
    <Section title="Lines">
      <OneAccount words="Only one account." all="All lines" />
      {!data ? (
        <Muted>{isError ? "The lines of the day could not be read." : "Loading…"}</Muted>
      ) : data.items.length > 0 ? (
        <>
          <LinesTable lines={data.items} />
          <Muted>A share is the figure of the day, times the units of the account, divided by the units on issue, to 8 decimals.</Muted>
        </>
      ) : accountId ? (
        <Muted>This account has no line on this day: it held no unit at the end of the day before.</Muted>
      ) : (
        <Muted>This day has no line.</Muted>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={goTo} />
    </Section>
  );
}

function AttributionOfDay({ date }: { date: string }) {
  const { fund, base } = useFundTaxPage();
  const { data, error } = useGetFundAttributionQuery({ fundId: fund.id, date });

  // 404 for a day with no attribution, 400 for an address that is not a date.
  if (isNotFound(error) || isRefusal(error)) {
    return (
      <Section title={`Attribution of ${date}`}>
        <Muted>This day is not attributed.</Muted>
        <p className="text-sm">
          <Link to={`${base}/attributions`} className={recordLinkClass}>All days</Link>
        </p>
      </Section>
    );
  }
  if (error || !data) {
    return <Muted>{error ? "The attribution could not be read." : "Loading…"}</Muted>;
  }
  return (
    <div className="flex flex-col gap-6">
      <Head day={data} />
      <Lines date={data.date} />
    </div>
  );
}

/** adviser-portal-fund-tax "The attribution of a day" (FT3, FT4). */
export function FundAttributionPage() {
  const { date = "" } = useParams();
  const { settings } = useFundTaxPage();
  return settings ? <AttributionOfDay date={date} /> : <NoTaxSettings />;
}
