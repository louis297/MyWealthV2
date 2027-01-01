import { useState } from "react";
import { Link } from "react-router";
import { FilterBar, Muted, recordLinkClass, Section, SelectField } from "@/components/portal";
import { Card, CardContent } from "@/components/ui/card";
import { SelectItem } from "@/components/ui/select";
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from "@/components/ui/table";
import { Filter, TaxYearField } from "@/features/fundTax/filters";
import { type FundTaxYearSummary, useGetFundTaxYearsQuery } from "@/features/fundTax/fundTaxApi";
import { useFundTaxPage } from "@/features/fundTax/FundTaxPage";
import { amountsIn, centsText, daysOf, fileKindWords, yearNotComplete } from "@/features/fundTax/fundTaxText";
import { InlandRevenueFilesList } from "@/features/fundTax/InlandRevenueFilesList";
import { NoTaxSettings } from "@/features/fundTax/NoTaxSettings";
import { YearState } from "@/features/fundTax/YearState";
import { useListParams } from "@/features/managedFunds/useListParams";
import { Pager } from "@/shared/components/Pager";

function YearsTable({ years }: { years: FundTaxYearSummary[] }) {
  const { base } = useFundTaxPage();
  return (
    <Card className="gap-0 py-0">
      <CardContent className="px-0">
        <Table aria-label="Tax years">
          <TableHeader>
            <TableRow>
              <TableHead>Tax year</TableHead>
              <TableHead>Days</TableHead>
              <TableHead>State</TableHead>
              <TableHead numeric>Certificates</TableHead>
              <TableHead numeric className="whitespace-normal">Total income or loss</TableHead>
              <TableHead numeric className="whitespace-normal">Tax paid or credited</TableHead>
              <TableHead numeric className="whitespace-normal">Without an IRD number</TableHead>
            </TableRow>
          </TableHeader>
          <TableBody>
            {years.map((year) => (
              <TableRow key={year.taxYear}>
                <TableCell>
                  <Link to={`${base}/years/${year.taxYear}`} className={recordLinkClass}>{`Tax year ${year.taxYear}`}</Link>
                </TableCell>
                <TableCell>{daysOf(year)}</TableCell>
                <TableCell className="whitespace-normal">
                  <YearState year={year} />
                  {year.complete ? null : <span className="block text-xs">{yearNotComplete}</span>}
                </TableCell>
                <TableCell numeric>{year.certificateCount}</TableCell>
                <TableCell numeric>{centsText(year.totalIncome)}</TableCell>
                <TableCell numeric>{centsText(year.taxPaid)}</TableCell>
                <TableCell numeric>{year.holdersWithoutIrdNumber}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </CardContent>
    </Card>
  );
}

/** TS2. The page of this list is not in the address: the address has the filters and the page of the files under it. */
function Years() {
  const { fund } = useFundTaxPage();
  const [page, setPage] = useState(1);
  const { data, isError } = useGetFundTaxYearsQuery({ fundId: fund.id, page, pageSize: 20 });
  return (
    <Section title="Tax years">
      {!data ? (
        <Muted>{isError ? "The tax years of the fund could not be read." : "Loading…"}</Muted>
      ) : data.items.length === 0 ? (
        <Muted>This fund has no tax year yet. A tax year starts with the first quarter of the fund.</Muted>
      ) : (
        <>
          <Muted>{amountsIn(fund.baseCurrency)}</Muted>
          <YearsTable years={data.items} />
        </>
      )}
      <Pager page={page} pageSize={20} totalCount={data?.totalCount ?? 0} onPage={setPage} />
    </Section>
  );
}

/** TS3. A file is made where its figures are, so this section has no button (point 2). */
function FilesMade() {
  const { page, value, change, goTo } = useListParams();
  const [kind, taxYear] = [value("kind"), value("taxYear")];
  return (
    <Section title="Inland Revenue files">
      <InlandRevenueFilesList
        kind={kind}
        taxYear={taxYear}
        page={page}
        onPage={goTo}
        none={kind || taxYear ? "No file is in this filter." : "No file was made."}
        filters={(messages) => (
          <FilterBar>
            <Filter messages={messages.Kind}>
              <SelectField id="files-kind" label="Kind" value={kind} onChange={(event) => change({ kind: event.target.value })}>
                <SelectItem value="">All</SelectItem>
                {Object.entries(fileKindWords).map(([name, words]) => <SelectItem key={name} value={name}>{words}</SelectItem>)}
              </SelectField>
            </Filter>
            <Filter messages={messages.TaxYear}>
              <TaxYearField id="files-tax-year" value={taxYear} onChange={(year) => change({ taxYear: year })} />
            </Filter>
          </FilterBar>
        )}
      />
      <Muted>
        A periodic return file is made on the page of its quarter. The two files of a tax year are made on the page of the tax year.
      </Muted>
    </Section>
  );
}

/** adviser-portal-fund-tax-statements "The tab Tax years" (TS1 to TS3): the tax years of the fund, and the files that were made. */
export function FundTaxYearsTab() {
  const { settings } = useFundTaxPage();
  if (!settings) {
    return <NoTaxSettings />;
  }
  return (
    <div className="flex flex-col gap-6">
      <Muted>
        A tax year is the tax lines of this fund&apos;s applied quarters, summed for each unit holder and for the fund. The platform sums what
        it stored. It files nothing with Inland Revenue and pays nothing.
      </Muted>
      <Years />
      <FilesMade />
    </div>
  );
}
