import { useState } from "react";
import { Link } from "react-router";
import { FilterBar, Messages, Muted, recordLinkClass, Section, SelectField } from "@/components/portal";
import { Button } from "@/components/ui/button";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { isRefusal, problemsOf } from "@/features/dueDiligence/problems";
import { type CustomerFundTaxYear as FundTaxYear, type UnitHolderTaxSummary, useLazyGetCustomerFundTaxYearQuery } from "@/features/fundTax/fundTaxApi";
import { centsText, netTaxWords } from "@/features/fundTax/fundTaxText";
import { YearState } from "@/features/fundTax/YearState";
import { waitsClass } from "@/features/managedFunds/fundText";
import { reportableTaxYears, taxYearLabel } from "@/shared/time/taxYears";

const title = "Managed funds in a tax year";

/** The columns of section 8 of the Tax Year Income Summary (fund-tax-statements R43). */
function SummariesTable({ summaries }: { summaries: UnitHolderTaxSummary[] }) {
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label={title}>
          <TableHeader>
            <TableRow>
              <TableHead>Fund</TableHead>
              <TableHead>Account</TableHead>
              <TableHead>Reference</TableHead>
              <TableHead numeric className="whitespace-normal">Taxable income or loss</TableHead>
              <TableHead numeric className="whitespace-normal">Of which not taxed by the fund</TableHead>
              <TableHead numeric className="whitespace-normal">Tax paid by the fund</TableHead>
              <TableHead numeric className="whitespace-normal">Tax credits the fund used</TableHead>
              <TableHead className="whitespace-normal">Rate at the end of the year</TableHead>
              <TableHead>State</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {summaries.map((summary) => (
              <TableRow key={`${summary.managedFundId} ${summary.accountId}`}>
                <TableCell className="min-w-32 whitespace-normal">{`${summary.managedFundName} (${summary.symbol})`}</TableCell>
                <TableCell className="whitespace-normal">
                  <Link to={`/accounts/${summary.accountId}`} className={recordLinkClass}>{summary.accountName}</Link>
                </TableCell>
                <TableCell>{summary.certificateReference}</TableCell>
                <TableCell numeric>{centsText(summary.attributedIncome)}</TableCell>
                <TableCell numeric>{centsText(summary.zeroRatedIncome)}</TableCell>
                <TableCell numeric className="whitespace-normal">
                  {centsText(summary.netTax)}
                  <span className="block text-xs text-muted-foreground">{netTaxWords(summary.netTax)}</span>
                </TableCell>
                <TableCell numeric>{centsText(summary.creditsUsed)}</TableCell>
                <TableCell>{`${summary.rateAtYearEnd} %`}</TableCell>
                <TableCell className="whitespace-normal"><YearState year={summary} /></TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

function Year({ year: { summaries, notices }, taxYear }: { year: FundTaxYear; taxYear: string }) {
  if (summaries.length === 0) {
    return <Muted>{`No income of a managed fund was attributed to this customer in tax year ${taxYear}.`}</Muted>;
  }
  return (
    <>
      <SummariesTable summaries={summaries} />
      {notices.map(({ notice, managedFundId }) => (
        <p key={`${notice} ${managedFundId}`} className={`text-sm ${waitsClass}`}>
          {notice === "FundTaxYearNotFinal"
            ? `${summaries.find((summary) => summary.managedFundId === managedFundId)?.managedFundName}: the tax of this fund for tax year ${taxYear} is not final. The row shows the quarters applied so far.`
            : notice}
        </p>
      ))}
    </>
  );
}

/**
 * adviser-portal-fund-tax-statements "Managed funds in a tax year" (TS30), under the investor rate on the customer page: the tax
 * summaries of the Customer in every fund and Account. The read is heavy, so nothing is read until a person asks (point 11).
 */
export function CustomerFundTaxYear({ customerId }: { customerId: string }) {
  const [years] = useState(() => reportableTaxYears());
  const [taxYear, setTaxYear] = useState(String(years[0]));
  const [asked, setAsked] = useState<string | null>(null);
  const [read, { data, error, isFetching }] = useLazyGetCustomerFundTaxYearQuery();

  function show() {
    setAsked(taxYear);
    void read({ customerId, taxYear });
  }

  return (
    <Section title={title}>
      <FilterBar>
        <SelectField
          id="fund-tax-year" width="long" label="Tax year" value={taxYear}
          onChange={(event) => {
            setTaxYear(event.target.value);
            // What is shown is of the year that was asked for, so it goes when another is chosen.
            setAsked(null);
          }}
        >
          {years.map((year) => <SelectItem key={year} value={String(year)}>{taxYearLabel(year)}</SelectItem>)}
        </SelectField>
        <Button type="button" variant="outline" disabled={isFetching} onClick={show}>Show</Button>
      </FilterBar>
      {asked === null ? null : isFetching ? (
        <Muted>Loading…</Muted>
      ) : error ? (
        isRefusal(error) ? <Messages messages={problemsOf(error).general} /> : <Muted>The tax year could not be read.</Muted>
      ) : data ? (
        <Year year={data} taxYear={asked} />
      ) : null}
      <Muted>
        The Tax Year Income Summary of the same tax year lists these rows in its section 8, in no total of its other sections. The Fund Tax
        Statement shows each quarter, the rate and the credits. Both are run on the tab Reports.
      </Muted>
      <Muted>The tax year of a managed fund is cut by UTC date. The rest of a customer&apos;s tax year is cut by New Zealand time.</Muted>
    </Section>
  );
}
