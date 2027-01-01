import { type ReactNode, useState } from "react";
import { Link } from "react-router";
import { useAppSelector } from "@/app/hooks";
import { Muted, recordLinkClass, Section } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { type AccountFundTaxSummary, useGetAccountFundTaxSummariesQuery } from "@/features/fundTax/fundTaxApi";
import { centsText, netTaxWords, rateChangedSentence } from "@/features/fundTax/fundTaxText";
import { YearState } from "@/features/fundTax/YearState";
import { formatUnits } from "@/features/managedFunds/units";
import { canReadManagedFunds, isComplianceOfficer } from "@/features/session/roles";
import { Pager } from "@/shared/components/Pager";

function Figures({ label, rows }: { label: string; rows: [name: string, value: string, under?: string | null][] }) {
  return (
    <dl aria-label={label} className="flex flex-col gap-1 text-sm tabular-nums">
      {rows.map(([name, value, under]) => (
        <div key={name} className="grid gap-x-4 sm:grid-cols-[16rem_1fr]">
          <dt className="text-muted-foreground">{name}</dt>
          <dd>
            {value}
            {under ? <span className="block text-xs text-muted-foreground">{under}</span> : null}
          </dd>
        </div>
      ))}
    </dl>
  );
}

function Part({ title, children }: { title: string; children: ReactNode }) {
  return (
    <div className="flex flex-col gap-2">
      <h4 className="text-sm font-medium">{title}</h4>
      {children}
    </div>
  );
}

/** What was taxed at each rate, for a year with more than one. */
function RatesTable({ byRate }: Pick<AccountFundTaxSummary, "byRate">) {
  const label = "At each rate";
  return (
    <Part title={label}>
      <Table aria-label={label}>
        <TableHeader>
          <TableRow>
            <TableHead>Rate</TableHead>
            <TableHead numeric>Income</TableHead>
            <TableHead numeric>Tax before credits</TableHead>
            <TableHead numeric>Credits used</TableHead>
            <TableHead numeric>Net tax</TableHead>
          </TableRow>
        </TableHeader>
        <TableBody>
          {byRate.map((rate) => (
            <TableRow key={rate.ratePercent}>
              <TableCell>{`${rate.ratePercent} %`}</TableCell>
              <TableCell numeric>{centsText(rate.attributedIncome)}</TableCell>
              <TableCell numeric>{centsText(rate.grossTax)}</TableCell>
              <TableCell numeric>{centsText(rate.creditsUsed)}</TableCell>
              <TableCell numeric>{centsText(rate.netTax)}</TableCell>
            </TableRow>
          ))}
        </TableBody>
      </Table>
    </Part>
  );
}

/** One year of one fund, under the labels of the Fund Tax Statement (fund-tax-statements R20). */
function SummaryCard({ summary }: { summary: AccountFundTaxSummary }) {
  // An Adviser opens no page under /managed-funds (fund-tax R1).
  const opensFunds = canReadManagedFunds(useAppSelector((state) => state.session.currentUser?.role));
  const { managedFundName, lines } = summary;
  const rest = ` (${summary.symbol}), tax year ${summary.taxYear}`;
  const hasLeft = lines.some(({ outcome }) => outcome === "Exited");
  const notTaxed = "Not taxed by the fund";
  return (
    <Card>
      <CardContent className="flex flex-col gap-4">
        <div className="flex flex-col gap-1 text-sm">
          <h3 className="font-semibold">
            {opensFunds ? <Link to={`/managed-funds/${summary.managedFundId}/tax`} className={recordLinkClass}>{managedFundName}</Link> : managedFundName}
            {rest}
          </h3>
          <p className="flex flex-wrap gap-x-4 gap-y-1">
            <YearState year={summary} />
            <span>{`Reference: ${summary.certificateReference}`}</span>
          </p>
        </div>
        <Figures
          label={`${managedFundName}${rest}`}
          rows={[
            ["Taxable income or loss", centsText(summary.attributedIncome)],
            ["Tax before credits", centsText(summary.grossTax)],
            ["Foreign tax credits used", centsText(summary.foreignTaxCreditsUsed)],
            ["Imputation credits used", centsText(summary.imputationCreditsUsed)],
            ["Credits used", centsText(summary.creditsUsed)],
            ["Net tax", centsText(summary.netTax), netTaxWords(summary.netTax)],
            ["Rate at the end of the year", `${summary.rateAtYearEnd} %`, summary.rateChanged ? rateChangedSentence : null],
            ["Units cancelled", formatUnits(summary.unitsCancelled)],
            ["Units issued", formatUnits(summary.unitsIssued)],
          ]}
        />
        {summary.foreignTaxCreditsNotUsed > 0 ? (
          <p className="text-sm">{`Foreign tax credits the fund could not use: ${centsText(summary.foreignTaxCreditsNotUsed)}.`}</p>
        ) : null}
        {summary.byRate.length > 1 ? <RatesTable byRate={summary.byRate} /> : null}
        {hasLeft || lines.some(({ outcome }) => outcome === "ZeroRated") ? (
          <Part title={notTaxed}>
            <Figures
              label={notTaxed}
              rows={[
                ["Income or loss", centsText(summary.zeroRatedIncome)],
                ["Foreign tax credits", centsText(summary.zeroRatedForeignTaxCredits)],
                ["Imputation credits", centsText(summary.zeroRatedImputationCredits)],
              ]}
            />
            {hasLeft ? <p className="text-sm">{`Paid to Inland Revenue when the unit holder left: ${centsText(summary.exitPayment)}`}</p> : null}
          </Part>
        ) : null}
        {lines.length > 0 ? <Muted>{`Quarters: ${lines[0].from} to ${lines[lines.length - 1].to}`}</Muted> : null}
      </CardContent>
    </Card>
  );
}

/**
 * adviser-portal-fund-tax-statements "The page of an Account" (TS31, TS32): the tax summaries over the tax lines they sum. It lists no
 * line (point 10). Its page is not in the address, which has the page of the lines.
 */
export function AccountFundTaxSummaries({ accountId, customerId }: { accountId: string; customerId: string }) {
  const officer = isComplianceOfficer(useAppSelector((state) => state.session.currentUser?.role));
  const [page, setPage] = useState(1);
  const { data, isError } = useGetAccountFundTaxSummariesQuery({ accountId, page, pageSize: 20 });
  if (!data) {
    return isError ? <Muted>The tax years of this account could not be read.</Muted> : null;
  }
  if (data.totalCount === 0) {
    return null;
  }
  return (
    <Section title="By tax year">
      {data.items.map((summary) => <SummaryCard key={`${summary.managedFundId} ${summary.taxYear}`} summary={summary} />)}
      <Pager page={page} pageSize={20} totalCount={data.totalCount} onPage={setPage} />
      {officer ? null : (
        <Muted>
          {"The Fund Tax Statement of a tax year prints these figures. It is run on the tab "}
          <Link to={`/customers/${customerId}/reports`} className={recordLinkClass}>Reports</Link>
          {" of the customer."}
        </Muted>
      )}
    </Section>
  );
}
